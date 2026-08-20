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
            catch
            {
                DisposeSubscriptions();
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

            DisposeSubscriptions();

            Changed = null;
            Failed = null;
            _disposed = true;
        }

        private void DisposeSubscriptions()
        {
            for (int index = 0; index < _subscriptions.Length; index++)
            {
                _subscriptions[index]?.Dispose();
                _subscriptions[index] = null;
            }
        }

        private void HandleChanged(
            AnalyticsUserPropertyBinding binding,
            object value)
        {
            try
            {
                Changed?.Invoke(binding.ConvertChangedValue(value));
            }
            catch (Exception exception)
            {
                Failed?.Invoke(exception);
                Debug.LogException(exception, binding.Source);
            }
        }
    }
}
