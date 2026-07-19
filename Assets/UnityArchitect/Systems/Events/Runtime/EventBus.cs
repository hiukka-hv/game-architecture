using System;
using System.Collections.Generic;
using System.Threading;

namespace UnityArchitect.Systems.Events
{
    internal sealed class EventBus : IEventBus, IDisposable
    {
        private readonly object _gate = new object();
        private readonly Dictionary<Type, List<Subscription>> _subscriptions =
            new Dictionary<Type, List<Subscription>>();

        private long _nextOrder;
        private int _subscriberCount;
        private bool _disposed;

        public int SubscriberCount
        {
            get
            {
                lock (_gate)
                {
                    return _subscriberCount;
                }
            }
        }

        public IDisposable Subscribe<TEvent>(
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

                if (!_subscriptions.TryGetValue(
                        eventType,
                        out List<Subscription> entries))
                {
                    entries = new List<Subscription>();
                    _subscriptions.Add(eventType, entries);
                }

                Subscription subscription = new Subscription(
                    this,
                    eventType,
                    value => handler((TEvent)value),
                    priority,
                    _nextOrder++);

                entries.Add(subscription);
                entries.Sort(CompareSubscriptions);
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
                        out List<Subscription> entries) ||
                    entries.Count == 0)
                {
                    return;
                }

                snapshot = entries.ToArray();
            }

            List<Exception> exceptions = null;

            for (int index = 0; index < snapshot.Length; index++)
            {
                try
                {
                    snapshot[index].Invoke(message);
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
                    out List<Subscription> entries)
                    ? entries.Count
                    : 0;
            }
        }

        public void Clear()
        {
            lock (_gate)
            {
                ThrowIfDisposed();
                ClearCore();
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
                        out List<Subscription> entries) ||
                    !entries.Remove(subscription))
                {
                    return;
                }

                _subscriberCount--;

                if (entries.Count == 0)
                {
                    _subscriptions.Remove(subscription.EventType);
                }
            }
        }

        private void ClearCore()
        {
            foreach (List<Subscription> entries in _subscriptions.Values)
            {
                for (int index = 0; index < entries.Count; index++)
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

        private sealed class Subscription : IDisposable
        {
            private EventBus _owner;
            private readonly Action<object> _handler;
            private int _active = 1;

            public Type EventType { get; }
            public int Priority { get; }
            public long Order { get; }

            public Subscription(
                EventBus owner,
                Type eventType,
                Action<object> handler,
                int priority,
                long order)
            {
                _owner = owner;
                EventType = eventType;
                _handler = handler;
                Priority = priority;
                Order = order;
            }

            public void Invoke(object message)
            {
                if (Volatile.Read(ref _active) != 0)
                {
                    _handler(message);
                }
            }

            public void Dispose()
            {
                if (Interlocked.Exchange(ref _active, 0) == 0)
                {
                    return;
                }

                EventBus owner = Interlocked.Exchange(ref _owner, null);
                owner?.Unsubscribe(this);
            }

            public void Deactivate()
            {
                Interlocked.Exchange(ref _active, 0);
                Interlocked.Exchange(ref _owner, null);
            }
        }
    }
}
