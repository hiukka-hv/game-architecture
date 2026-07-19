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
            _returning = new HashSet<T>(ReferenceComparer.Instance);

            for (int index = 0; index < initialCapacity; index++)
            {
                T item = CreateItem();
                _inactive.Push(item);
                _inactiveLookup.Add(item);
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
            }

            try
            {
                _onRent?.Invoke(item);
                return item;
            }
            catch
            {
                DestroyRentedAfterFailure(item);
                throw;
            }
        }

        public void Return(T item)
        {
            if (item == null)
            {
                throw new ArgumentNullException(nameof(item));
            }

            bool destroyImmediately;

            lock (_gate)
            {
                if (!_owned.Contains(item))
                {
                    throw new InvalidOperationException(
                        "The object does not belong to this pool.");
                }

                if (_inactiveLookup.Contains(item))
                {
                    throw new InvalidOperationException(
                        "The object has already been returned to this pool.");
                }

                if (!_returning.Add(item))
                {
                    throw new InvalidOperationException(
                        "The object is already being returned to this pool.");
                }

                destroyImmediately = _disposed;

                if (destroyImmediately)
                {
                    _returning.Remove(item);
                    _owned.Remove(item);
                    _countAll = Math.Max(0, _countAll - 1);
                }
            }

            if (destroyImmediately)
            {
                DestroyItem(item);
                return;
            }

            try
            {
                _onReturn?.Invoke(item);
            }
            catch
            {
                lock (_gate)
                {
                    _returning.Remove(item);
                    _owned.Remove(item);
                    _countAll = Math.Max(0, _countAll - 1);
                }

                DestroyItem(item);
                throw;
            }

            bool retain;

            lock (_gate)
            {
                _returning.Remove(item);
                retain = !_disposed && _inactive.Count < _maximumSize;

                if (retain)
                {
                    _inactive.Push(item);
                    _inactiveLookup.Add(item);
                }
                else
                {
                    _owned.Remove(item);
                    _countAll = Math.Max(0, _countAll - 1);
                }
            }

            if (!retain)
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
                items = _inactive.ToArray();
                _inactive.Clear();
                _inactiveLookup.Clear();
                for (int index = 0; index < items.Length; index++)
                {
                    _owned.Remove(items[index]);
                }
                _countAll -= items.Length;
            }

            for (int index = 0; index < items.Length; index++)
            {
                DestroyItem(items[index]);
            }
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
                items = _inactive.ToArray();
                _inactive.Clear();
                _inactiveLookup.Clear();
                for (int index = 0; index < items.Length; index++)
                {
                    _owned.Remove(items[index]);
                }
                _countAll -= items.Length;
            }

            for (int index = 0; index < items.Length; index++)
            {
                DestroyItem(items[index]);
            }
        }

        private T CreateItem()
        {
            T item = _create();

            if (item == null)
            {
                throw new InvalidOperationException(
                    "Object pool factory returned null.");
            }

            _countAll++;
            _owned.Add(item);
            return item;
        }

        private void DestroyRentedAfterFailure(T item)
        {
            lock (_gate)
            {
                _owned.Remove(item);
                _countAll = Math.Max(0, _countAll - 1);
            }

            DestroyItem(item);
        }

        private void DestroyItem(T item)
        {
            _onDestroy?.Invoke(item);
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
