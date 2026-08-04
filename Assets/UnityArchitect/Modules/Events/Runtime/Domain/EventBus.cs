using System;
using System.Collections.Generic;
using System.Threading;

namespace UnityArchitect.Systems.Events
{
    internal sealed class EventBus : IEventBus, IDisposable
    {
        private readonly object _gate = new object();
        private readonly Dictionary<Type, Subscription[]> _subscriptions =
            new Dictionary<Type, Subscription[]>();

        private long _nextOrder;
        private int _subscriberCount;
        private bool _disposed;

        public int SubscriberCount
        {
            get
            {
                lock (_gate)
                {
                    ThrowIfDisposed();
                    return _subscriberCount;
                }
            }
        }

        public IEventSubscription Subscribe<TEvent>(
            Action<TEvent> handler,
            int priority = 0)
        {
            if (handler == null)
            {
                throw new ArgumentNullException(nameof(handler));
            }

            lock (_gate)
            {
                ThrowIfDisposed();

                Type eventType = typeof(TEvent);

                _subscriptions.TryGetValue(
                    eventType,
                    out Subscription[] entries);

                Subscription subscription = new Subscription<TEvent>(
                    this,
                    eventType,
                    handler,
                    priority,
                    _nextOrder++);

                Subscription[] updated = new Subscription[
                    (entries?.Length ?? 0) + 1];
                if (entries != null)
                {
                    Array.Copy(entries, updated, entries.Length);
                }

                updated[updated.Length - 1] = subscription;
                Array.Sort(updated, CompareSubscriptions);
                _subscriptions[eventType] = updated;
                _subscriberCount++;
                return subscription;
            }
        }

        public void Publish<TEvent>(TEvent message)
        {
            Subscription[] snapshot;

            lock (_gate)
            {
                ThrowIfDisposed();

                if (!_subscriptions.TryGetValue(
                        typeof(TEvent),
                        out snapshot) ||
                    snapshot.Length == 0)
                {
                    return;
                }
            }

            List<Exception> exceptions = null;

            for (int index = 0; index < snapshot.Length; index++)
            {
                try
                {
                    ((Subscription<TEvent>)snapshot[index]).Invoke(message);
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
                throw new AggregateException(
                    $"One or more subscribers failed while publishing '{typeof(TEvent).FullName}'.",
                    exceptions);
            }
        }

        public int GetSubscriberCount<TEvent>()
        {
            lock (_gate)
            {
                ThrowIfDisposed();

                return _subscriptions.TryGetValue(
                    typeof(TEvent),
                    out Subscription[] entries)
                    ? entries.Length
                    : 0;
            }
        }

        public void Dispose()
        {
            lock (_gate)
            {
                if (_disposed)
                {
                    return;
                }

                ClearCore();
                _disposed = true;
            }
        }

        private void Unsubscribe(Subscription subscription)
        {
            lock (_gate)
            {
                if (!_subscriptions.TryGetValue(
                        subscription.EventType,
                        out Subscription[] entries))
                {
                    return;
                }

                int removedIndex = Array.IndexOf(entries, subscription);
                if (removedIndex < 0)
                {
                    return;
                }

                _subscriberCount--;

                if (entries.Length == 1)
                {
                    _subscriptions.Remove(subscription.EventType);
                    return;
                }

                Subscription[] updated =
                    new Subscription[entries.Length - 1];
                Array.Copy(entries, 0, updated, 0, removedIndex);
                Array.Copy(
                    entries,
                    removedIndex + 1,
                    updated,
                    removedIndex,
                    entries.Length - removedIndex - 1);
                _subscriptions[subscription.EventType] = updated;
            }
        }

        private void ClearCore()
        {
            foreach (Subscription[] entries in _subscriptions.Values)
            {
                for (int index = 0; index < entries.Length; index++)
                {
                    entries[index].Deactivate();
                }
            }

            _subscriptions.Clear();
            _subscriberCount = 0;
        }

        private void ThrowIfDisposed()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(EventBus));
            }
        }

        private static int CompareSubscriptions(
            Subscription left,
            Subscription right)
        {
            int priority = right.Priority.CompareTo(left.Priority);
            return priority != 0
                ? priority
                : left.Order.CompareTo(right.Order);
        }

        private abstract class Subscription : IEventSubscription
        {
            private EventBus _owner;
            private int _active = 1;

            public Type EventType { get; }
            public int Priority { get; }
            public long Order { get; }

            public Subscription(
                EventBus owner,
                Type eventType,
                int priority,
                long order)
            {
                _owner = owner;
                EventType = eventType;
                Priority = priority;
                Order = order;
            }

            public bool IsActive =>
                Volatile.Read(ref _active) != 0;

            public void Dispose()
            {
                if (Interlocked.Exchange(ref _active, 0) == 0)
                {
                    return;
                }

                EventBus owner = Interlocked.Exchange(ref _owner, null);

                try
                {
                    owner?.Unsubscribe(this);
                }
                finally
                {
                    ReleaseHandler();
                }
            }

            public void Deactivate()
            {
                Interlocked.Exchange(ref _active, 0);
                Interlocked.Exchange(ref _owner, null);
                ReleaseHandler();
            }

            protected abstract void ReleaseHandler();
        }

        private sealed class Subscription<TEvent> : Subscription
        {
            private Action<TEvent> _handler;

            public Subscription(
                EventBus owner,
                Type eventType,
                Action<TEvent> handler,
                int priority,
                long order)
                : base(owner, eventType, priority, order)
            {
                _handler = handler;
            }

            public void Invoke(TEvent message)
            {
                Action<TEvent> handler =
                    Volatile.Read(ref _handler);

                if (IsActive && handler != null)
                {
                    handler(message);
                }
            }

            protected override void ReleaseHandler()
            {
                Interlocked.Exchange(ref _handler, null);
            }
        }
    }
}
