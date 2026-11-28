using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading;
using UnityEngine;
using Object = UnityEngine.Object;

namespace UnityArchitect.Platforms.Unity.Events
{
    public interface IScriptableSubscription : IDisposable
    {
        bool IsActive { get; }
    }

    internal sealed class ScriptableSignal<T>
    {
        private readonly object _gate = new object();
        private Subscription[] _subscriptions =
            Array.Empty<Subscription>();
        private long _nextOrder;
        private int _version;

        public int SubscriberCount
        {
            get
            {
                lock (_gate)
                {
                    return _subscriptions.Length;
                }
            }
        }

        public int Version => Volatile.Read(ref _version);

        public IScriptableSubscription Subscribe(
            Action<T> handler,
            int priority,
            Object owner,
            string description,
            Delegate diagnosticHandler = null)
        {
            if (handler == null)
            {
                throw new ArgumentNullException(nameof(handler));
            }

            // Diagnostic names are resolved only when an inspector asks, so
            // subscribing (for example on every pooled-object enable) stays free
            // of reflection and string building.
            var subscription = new Subscription(
                this,
                handler,
                priority,
                Interlocked.Increment(ref _nextOrder),
                owner,
                NormalizeDescription(description),
                diagnosticHandler ?? handler);

            lock (_gate)
            {
                Subscription[] updated =
                    new Subscription[_subscriptions.Length + 1];
                Array.Copy(
                    _subscriptions,
                    updated,
                    _subscriptions.Length);
                updated[updated.Length - 1] = subscription;
                Array.Sort(updated, CompareSubscriptions);
                _subscriptions = updated;
                Interlocked.Increment(ref _version);
            }

            return subscription;
        }

        public void Raise(T value)
        {
            Subscription[] snapshot;

            lock (_gate)
            {
                snapshot = _subscriptions;
            }

            List<Exception> failures = null;

            for (int index = 0; index < snapshot.Length; index++)
            {
                try
                {
                    snapshot[index].Invoke(value);
                }
                catch (Exception exception)
                {
                    failures ??= new List<Exception>();
                    failures.Add(exception);
                }
            }

            if (failures != null)
            {
                throw new AggregateException(
                    "One or more Scriptable Event subscribers failed.",
                    failures);
            }
        }

        public ScriptableSubscriberInfo[] GetSubscriberSnapshot()
        {
            lock (_gate)
            {
                var snapshot = new ScriptableSubscriberInfo[
                    _subscriptions.Length];

                for (int index = 0;
                     index < _subscriptions.Length;
                     index++)
                {
                    snapshot[index] =
                        _subscriptions[index].CreateInfo();
                }

                return snapshot;
            }
        }

        public void Clear()
        {
            Subscription[] removed;

            lock (_gate)
            {
                if (_subscriptions.Length == 0)
                {
                    return;
                }

                removed = _subscriptions;
                _subscriptions = Array.Empty<Subscription>();
                Interlocked.Increment(ref _version);
            }

            for (int index = 0; index < removed.Length; index++)
            {
                removed[index].Deactivate();
            }
        }

        private void Unsubscribe(Subscription subscription)
        {
            lock (_gate)
            {
                int removedIndex =
                    Array.IndexOf(_subscriptions, subscription);
                if (removedIndex < 0)
                {
                    return;
                }

                if (_subscriptions.Length == 1)
                {
                    _subscriptions = Array.Empty<Subscription>();
                }
                else
                {
                    var updated = new Subscription[
                        _subscriptions.Length - 1];
                    Array.Copy(
                        _subscriptions,
                        0,
                        updated,
                        0,
                        removedIndex);
                    Array.Copy(
                        _subscriptions,
                        removedIndex + 1,
                        updated,
                        removedIndex,
                        _subscriptions.Length - removedIndex - 1);
                    _subscriptions = updated;
                }

                Interlocked.Increment(ref _version);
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

        private static string NormalizeDescription(string value)
        {
            return string.IsNullOrWhiteSpace(value)
                ? string.Empty
                : value.Trim();
        }

        private sealed class Subscription : IScriptableSubscription
        {
            private ScriptableSignal<T> _ownerSignal;
            private Action<T> _handler;
            private Object _owner;
            private int _active = 1;

            public int Priority { get; }
            public long Order { get; }
            public string Description { get; }

            private Delegate _diagnostic;
            private string _targetType;
            private string _methodName;

            public bool IsActive =>
                Volatile.Read(ref _active) != 0;

            public Subscription(
                ScriptableSignal<T> ownerSignal,
                Action<T> handler,
                int priority,
                long order,
                Object owner,
                string description,
                Delegate diagnostic)
            {
                _ownerSignal = ownerSignal;
                _handler = handler;
                _owner = owner;
                Priority = priority;
                Order = order;
                Description = description;
                _diagnostic = diagnostic;
            }

            public void Invoke(T value)
            {
                Action<T> handler = Volatile.Read(ref _handler);
                if (IsActive && handler != null)
                {
                    handler(value);
                }
            }

            public ScriptableSubscriberInfo CreateInfo()
            {
                ResolveDiagnosticNames();

                return new ScriptableSubscriberInfo(
                    _owner,
                    Description,
                    _targetType,
                    _methodName,
                    Priority,
                    IsActive);
            }

            private void ResolveDiagnosticNames()
            {
                Delegate diagnostic = Volatile.Read(ref _diagnostic);
                if (_methodName != null || diagnostic == null)
                {
                    return;
                }

                MethodInfo method = diagnostic.Method;
                Type targetType =
                    diagnostic.Target?.GetType() ?? method.DeclaringType;
                _targetType = targetType?.FullName ?? string.Empty;
                _methodName = method.Name;
            }

            public void Dispose()
            {
                if (Interlocked.Exchange(ref _active, 0) == 0)
                {
                    return;
                }

                ScriptableSignal<T> signal =
                    Interlocked.Exchange(ref _ownerSignal, null);

                try
                {
                    signal?.Unsubscribe(this);
                }
                finally
                {
                    ReleaseReferences();
                }
            }

            public void Deactivate()
            {
                Interlocked.Exchange(ref _active, 0);
                Interlocked.Exchange(ref _ownerSignal, null);
                ReleaseReferences();
            }

            private void ReleaseReferences()
            {
                Interlocked.Exchange(ref _handler, null);
                Interlocked.Exchange(ref _diagnostic, null);
                _owner = null;
            }
        }
    }
}
