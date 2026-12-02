using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace UnityArchitect.Systems.Pooling
{
    internal sealed class ObjectPool<T> : IObjectPool<T> where T : class
    {
        private readonly object _gate = new object();
        private readonly Func<T> _create;
        private readonly Action<T> _onRent;
        private readonly Action<T> _onReturn;
        private readonly Action<T> _onDestroy;
        private readonly int _maximumSize;
        private readonly Stack<T> _inactive;
        private readonly HashSet<T> _inactiveLookup;
        private readonly HashSet<T> _owned;
        private readonly HashSet<T> _renting;
        private readonly HashSet<T> _returning;

        private int _countAll;
        private bool _disposed;

        public int CountAll
        {
            get
            {
                lock (_gate)
                {
                    return _countAll;
                }
            }
        }

        public int CountInactive
        {
            get
            {
                lock (_gate)
                {
                    return _inactive.Count;
                }
            }
        }

        public int CountActive
        {
            get
            {
                lock (_gate)
                {
                    return _countAll - _inactive.Count;
                }
            }
        }

        public ObjectPool(
            Func<T> create,
            Action<T> onRent,
            Action<T> onReturn,
            Action<T> onDestroy,
            int initialCapacity,
            int maximumSize)
        {
            _create = create
                ?? throw new ArgumentNullException(nameof(create));

            if (initialCapacity < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(initialCapacity));
            }

            if (maximumSize <= 0 || initialCapacity > maximumSize)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(maximumSize),
                    "Maximum size must be positive and at least the initial capacity.");
            }

            _onRent = onRent;
            _onReturn = onReturn;
            _onDestroy = onDestroy;
            _maximumSize = maximumSize;
            _inactive = new Stack<T>(initialCapacity);
            _inactiveLookup = new HashSet<T>(ReferenceComparer.Instance);
            _owned = new HashSet<T>(ReferenceComparer.Instance);
            _renting = new HashSet<T>(ReferenceComparer.Instance);
            _returning = new HashSet<T>(ReferenceComparer.Instance);

            try
            {
                for (int index = 0; index < initialCapacity; index++)
                {
                    T item = CreateItem();
                    _inactive.Push(item);
                    _inactiveLookup.Add(item);
                }
            }
            catch (Exception creationException)
            {
                T[] createdItems = _inactive.ToArray();
                _inactive.Clear();
                _inactiveLookup.Clear();
                _owned.Clear();
                _countAll = 0;

                try
                {
                    DestroyItems(createdItems);
                }
                catch (Exception cleanupException)
                {
                    throw new AggregateException(
                        "Object pool preload and rollback both failed.",
                        creationException,
                        cleanupException);
                }

                throw;
            }
        }

        public T Rent()
        {
            T item;

            lock (_gate)
            {
                ThrowIfDisposed();

                if (_inactive.Count > 0)
                {
                    item = _inactive.Pop();
                    _inactiveLookup.Remove(item);
                }
                else
                {
                    item = CreateItem();
                }

                _renting.Add(item);
            }

            try
            {
                _onRent?.Invoke(item);

                lock (_gate)
                {
                    _renting.Remove(item);
                }

                return item;
            }
            catch (Exception rentException)
            {
                try
                {
                    DestroyRentedAfterFailure(item);
                }
                catch (Exception destroyException)
                {
                    throw new AggregateException(
                        "Object pool rent and cleanup both failed.",
                        rentException,
                        destroyException);
                }

                throw;
            }
        }

        public void Return(T item)
        {
            if (item == null)
            {
                throw new ArgumentNullException(nameof(item));
            }

            if (BeginReturn(item))
            {
                DestroyItem(item);
                return;
            }

            RunReturnCallback(item);

            if (!TryRetain(item))
            {
                DestroyItem(item);
            }
        }

        public void Clear()
        {
            T[] items;

            lock (_gate)
            {
                ThrowIfDisposed();
                items = TakeInactiveNoLock();
            }

            DestroyItems(items);
        }

        public void Dispose()
        {
            T[] items;

            lock (_gate)
            {
                if (_disposed)
                {
                    return;
                }

                _disposed = true;
                items = TakeInactiveNoLock();
            }

            DestroyItems(items);
        }

        // Validates the item and marks it as being returned. Returns true when the pool is already
        // disposed, in which case the item is released here and the caller must destroy it.
        private bool BeginReturn(T item)
        {
            lock (_gate)
            {
                if (!_owned.Contains(item))
                {
                    throw new InvalidOperationException("The object does not belong to this pool.");
                }

                if (_inactiveLookup.Contains(item))
                {
                    throw new InvalidOperationException("The object has already been returned to this pool.");
                }

                if (_renting.Contains(item))
                {
                    throw new InvalidOperationException("The object is still being rented from this pool.");
                }

                if (!_returning.Add(item))
                {
                    throw new InvalidOperationException("The object is already being returned to this pool.");
                }

                if (!_disposed)
                {
                    return false;
                }

                ForgetNoLock(item);
                return true;
            }
        }

        private void RunReturnCallback(T item)
        {
            try
            {
                _onReturn?.Invoke(item);
            }
            catch (Exception returnException)
            {
                lock (_gate)
                {
                    ForgetNoLock(item);
                }

                try
                {
                    DestroyItem(item);
                }
                catch (Exception destroyException)
                {
                    throw new AggregateException(
                        "Object pool return and cleanup both failed.",
                        returnException,
                        destroyException);
                }

                throw;
            }
        }

        // Keeps the item as inactive, or releases it when the pool is full or disposed.
        // Returns false when the caller must destroy the item.
        private bool TryRetain(T item)
        {
            lock (_gate)
            {
                _returning.Remove(item);

                if (!_disposed && _inactive.Count < _maximumSize)
                {
                    _inactive.Push(item);
                    _inactiveLookup.Add(item);
                    return true;
                }

                ForgetNoLock(item);
                return false;
            }
        }

        // Stops tracking the item. Caller must hold _gate.
        private void ForgetNoLock(T item)
        {
            _renting.Remove(item);
            _returning.Remove(item);
            _owned.Remove(item);
            _countAll = Math.Max(0, _countAll - 1);
        }

        // Removes every inactive item from the pool. Caller must hold _gate.
        // The returned items are destroyed by the caller after the lock is released.
        private T[] TakeInactiveNoLock()
        {
            T[] items = _inactive.ToArray();
            _inactive.Clear();
            _inactiveLookup.Clear();

            for (int index = 0; index < items.Length; index++)
            {
                _owned.Remove(items[index]);
            }

            _countAll -= items.Length;
            return items;
        }

        private T CreateItem()
        {
            T item = _create();

            if (item == null)
            {
                throw new InvalidOperationException("Object pool factory returned null.");
            }

            if (!_owned.Add(item))
            {
                throw new InvalidOperationException(
                    "Object pool factory returned an instance that is " +
                    "already owned by this pool.");
            }

            _countAll++;
            return item;
        }

        private void DestroyRentedAfterFailure(T item)
        {
            lock (_gate)
            {
                ForgetNoLock(item);
            }

            DestroyItem(item);
        }

        private void DestroyItem(T item)
        {
            _onDestroy?.Invoke(item);
        }

        private void DestroyItems(T[] items)
        {
            List<Exception> exceptions = null;

            for (int index = 0; index < items.Length; index++)
            {
                try
                {
                    DestroyItem(items[index]);
                }
                catch (Exception exception)
                {
                    if (exceptions == null)
                    {
                        exceptions = new List<Exception>();
                    }

                    exceptions.Add(exception);
                }
            }

            if (exceptions != null)
            {
                throw new AggregateException("One or more pooled objects failed during destruction.", exceptions);
            }
        }

        private void ThrowIfDisposed()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(ObjectPool<T>));
            }
        }

        private sealed class ReferenceComparer : IEqualityComparer<T>
        {
            public static readonly ReferenceComparer Instance =
                new ReferenceComparer();

            public bool Equals(T left, T right) =>
                ReferenceEquals(left, right);

            public int GetHashCode(T value) =>
                RuntimeHelpers.GetHashCode(value);
        }
    }
}
