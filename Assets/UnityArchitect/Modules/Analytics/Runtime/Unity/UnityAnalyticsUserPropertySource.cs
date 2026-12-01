using System;
using System.Collections.Generic;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Events;
using UnityArchitect.Systems.Analytics;

namespace UnityArchitect.Platforms.Unity.Analytics
{
    internal sealed class UnityAnalyticsUserPropertySource :
        IAnalyticsUserPropertySource,
        IDisposable
    {
        private readonly AnalyticsUserPropertyBinding[] _bindings;
        private readonly IReadOnlyList<AnalyticsUserProperty> _current;
        private readonly IScriptableSubscription[] _subscriptions;
        private bool _disposed;

        public IReadOnlyList<AnalyticsUserProperty> Current => _current;

        public event Action<AnalyticsUserProperty> Changed;
        public event Action<Exception> Failed;

        public UnityAnalyticsUserPropertySource(AnalyticsConfig config)
        {
            if (config == null)
            {
                throw new ArgumentNullException(nameof(config));
            }

            config.Validate();
            _bindings = config.CopyUserPropertyBindings();
            string[] retired = config.CopyRetiredUserPropertyNames();
            var current = new AnalyticsUserProperty[
                _bindings.Length + retired.Length];
            _subscriptions = new IScriptableSubscription[_bindings.Length];

            try
            {
                for (int index = 0; index < _bindings.Length; index++)
                {
                    AnalyticsUserPropertyBinding binding = _bindings[index];
                    current[index] = binding.ReadCurrent();
                    _subscriptions[index] = binding.Source
                        .SubscribeChangedUntyped(
                            value => HandleChanged(binding, value),
                            owner: config,
                            description:
                                $"Analytics User Property " +
                                $"'{binding.PropertyName}'");
                }
            }
            catch (Exception constructionFailure)
            {
                _disposed = true;
                List<Exception> failures = DisposeSubscriptions();
                if (failures.Count > 0)
                {
                    failures.Insert(0, constructionFailure);
                    throw new AggregateException("Analytics User Property subscription rollback failed.", failures);
                }

                throw;
            }

            for (int index = 0; index < retired.Length; index++)
            {
                current[_bindings.Length + index] =
                    AnalyticsUserProperty.Clear(retired[index]);
            }

            _current = Array.AsReadOnly(current);
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            Changed = null;
            Failed = null;
            List<Exception> failures = DisposeSubscriptions();
            if (failures.Count > 0)
            {
                throw new AggregateException("Analytics User Property cleanup failed.", failures);
            }
        }

        private List<Exception> DisposeSubscriptions()
        {
            var failures = new List<Exception>();
            for (int index = _subscriptions.Length - 1; index >= 0; index--)
            {
                IScriptableSubscription subscription = _subscriptions[index];
                _subscriptions[index] = null;
                try
                {
                    subscription?.Dispose();
                }
                catch (Exception exception)
                {
                    failures.Add(exception);
                }
            }

            return failures;
        }

        private void HandleChanged(
            AnalyticsUserPropertyBinding binding,
            object value)
        {
            try
            {
                if (!_disposed)
                {
                    Changed?.Invoke(binding.ConvertChangedValue(value));
                }
            }
            catch (Exception exception)
            {
                Failed?.Invoke(exception);
                Debug.LogException(exception, binding.Source);
            }
        }
    }
}
