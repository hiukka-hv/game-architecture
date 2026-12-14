using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using global::Firebase.Analytics;
using UnityArchitect.Systems.Analytics;
using FirebaseRuntimeHost =
    global::UnityArchitect.Platforms.Unity.Firebase.FirebaseRuntime;

[assembly: InternalsVisibleTo("UnityArchitect.Platforms.Unity.Analytics.Firebase.Tests")]

namespace UnityArchitect.Platforms.Unity.Analytics.Firebase
{
    internal sealed partial class FirebaseAnalyticsProvider : IAnalyticsProvider
    {
        private readonly HashSet<string> _activeUserPropertyNames =
            new HashSet<string>(StringComparer.Ordinal);

        private readonly object _sync = new object();
        private bool _initialized;
        private bool _firebaseInitialized;
        private bool _disposed;

        public async Task InitializeAsync(bool collectionEnabled, CancellationToken cancellationToken = default)
        {
            bool alreadyInitialized;
            lock (_sync)
            {
                ThrowIfDisposed();
                cancellationToken.ThrowIfCancellationRequested();
                alreadyInitialized = _initialized;
                _initialized = true;
            }

            if (!collectionEnabled && !alreadyInitialized)
            {
                return;
            }

            try
            {
                await SetCollectionEnabledAsync(collectionEnabled, cancellationToken).ConfigureAwait(false);
            }
            catch
            {
                lock (_sync)
                {
                    if (!alreadyInitialized && !_disposed)
                    {
                        _initialized = false;
                    }
                }

                throw;
            }
        }

        public async Task SetCollectionEnabledAsync(bool enabled, CancellationToken cancellationToken = default)
        {
            lock (_sync)
            {
                ThrowIfDisposed();
                cancellationToken.ThrowIfCancellationRequested();
                if (!_initialized)
                {
                    throw new InvalidOperationException("Firebase Analytics provider is not initialized.");
                }

                if (!enabled && !_firebaseInitialized)
                {
                    return;
                }
            }

            if (enabled)
            {
                await EnsureFirebaseInitializedAsync(cancellationToken).ConfigureAwait(false);
            }

            await UniTask.SwitchToMainThread(cancellationToken);
            lock (_sync)
            {
                EnsureReady(cancellationToken);
                FirebaseAnalytics.SetAnalyticsCollectionEnabled(enabled);
                FirebaseAnalytics.SetConsent(CreateConsent(enabled));
            }
        }

        /// <summary>
        /// Consent Mode follows collection for analytics storage. Advertising consent stays denied: no consent
        /// source grants it yet, and the build starts every type denied.
        /// </summary>
        /// <summary>The consent types by name and whether each is granted, for tests that cannot see Firebase.</summary>
        internal static IReadOnlyDictionary<string, bool> DescribeConsent(bool analyticsAllowed)
        {
            var result = new Dictionary<string, bool>();
            foreach (KeyValuePair<ConsentType, ConsentStatus> entry in CreateConsent(analyticsAllowed))
            {
                result[entry.Key.ToString()] = entry.Value == ConsentStatus.Granted;
            }

            return result;
        }

        internal static Dictionary<ConsentType, ConsentStatus> CreateConsent(bool analyticsAllowed)
        {
            return new Dictionary<ConsentType, ConsentStatus>
            {
                { ConsentType.AnalyticsStorage, analyticsAllowed ? ConsentStatus.Granted : ConsentStatus.Denied },
                { ConsentType.AdStorage, ConsentStatus.Denied },
                { ConsentType.AdUserData, ConsentStatus.Denied },
                { ConsentType.AdPersonalization, ConsentStatus.Denied }
            };
        }

        public async Task SendBatchAsync(IReadOnlyList<AnalyticsEvent> events, CancellationToken cancellationToken = default)
        {
            lock (_sync)
            {
                EnsureReady(cancellationToken);
            }

            AnalyticsEvent[] batch = CaptureValidatedEvents(events);
            await UniTask.SwitchToMainThread(cancellationToken);
            foreach (AnalyticsEvent analyticsEvent in batch)
            {
                lock (_sync)
                {
                    EnsureReady(cancellationToken);
                    FirebaseAnalytics.LogEvent(analyticsEvent.Name, CreateParameters(analyticsEvent));
                }
            }
        }

        internal AnalyticsEvent[] CaptureValidatedEvents(IReadOnlyList<AnalyticsEvent> events)
        {
            if (events == null)
            {
                throw new ArgumentNullException(nameof(events));
            }

            var batch = new AnalyticsEvent[events.Count];
            for (int index = 0; index < batch.Length; index++)
            {
                batch[index] = events[index] ?? throw new ArgumentException(
                    $"Analytics event at index {index} is missing.",
                    nameof(events));
                ValidateEvent(batch[index]);
            }

            return batch;
        }

        public async Task ApplyUserPropertiesAsync(
            IReadOnlyList<AnalyticsUserProperty> properties,
            CancellationToken cancellationToken = default)
        {
            AnalyticsUserProperty[] batch;
            lock (_sync)
            {
                EnsureReady(cancellationToken);
                batch = PrepareUserPropertyBatch(properties, _activeUserPropertyNames);
            }

            await UniTask.SwitchToMainThread(cancellationToken);
            foreach (AnalyticsUserProperty property in batch)
            {
                lock (_sync)
                {
                    EnsureReady(cancellationToken);
                    if (IsUserId(property))
                    {
                        FirebaseAnalytics.SetUserId(property.HasValue ? property.Value.ToString() : null);
                        continue;
                    }

                    FirebaseAnalytics.SetUserProperty(property.Name, property.HasValue ? property.Value.ToString() : null);
                    if (property.HasValue)
                    {
                        _activeUserPropertyNames.Add(property.Name);
                    }
                    else
                    {
                        _activeUserPropertyNames.Remove(property.Name);
                    }
                }
            }
        }

        public Task FlushAsync(CancellationToken cancellationToken = default)
        {
            lock (_sync)
            {
                ThrowIfDisposed();
                cancellationToken.ThrowIfCancellationRequested();
            }

            // Firebase owns disk buffering, upload scheduling, and retry.
            return Task.CompletedTask;
        }

        public void Dispose()
        {
            bool disable;
            lock (_sync)
            {
                if (_disposed)
                {
                    return;
                }

                disable = _firebaseInitialized;
                _disposed = true;
                _initialized = false;
                _firebaseInitialized = false;
                _activeUserPropertyNames.Clear();
            }

            if (disable)
            {
                _ = DisableCollectionOnDisposeAsync();
            }
        }

        private static async Task DisableCollectionOnDisposeAsync()
        {
            try
            {
                await UniTask.SwitchToMainThread();
                FirebaseAnalytics.SetAnalyticsCollectionEnabled(false);
            }
            catch
            {
                // Shutdown must remain idempotent if the native SDK is gone.
            }
        }

        private async Task EnsureFirebaseInitializedAsync(CancellationToken cancellationToken)
        {
            lock (_sync)
            {
                ThrowIfDisposed();
                cancellationToken.ThrowIfCancellationRequested();
                if (_firebaseInitialized)
                {
                    return;
                }
            }

            await FirebaseRuntimeHost.InitializeAsync(cancellationToken).ConfigureAwait(false);
            await UniTask.SwitchToMainThread(cancellationToken);
            lock (_sync)
            {
                ThrowIfDisposed();
                cancellationToken.ThrowIfCancellationRequested();
                if (!_firebaseInitialized)
                {
                    FirebaseAnalytics.SetAnalyticsCollectionEnabled(false);
                    _firebaseInitialized = true;
                }
            }
        }

        private void EnsureReady(CancellationToken cancellationToken)
        {
            ThrowIfDisposed();
            cancellationToken.ThrowIfCancellationRequested();
            if (!_initialized || !_firebaseInitialized)
            {
                throw new InvalidOperationException("Firebase Analytics collection is not initialized.");
            }
        }

        private static Parameter[] CreateParameters(
            AnalyticsEvent analyticsEvent)
        {
            if (analyticsEvent.Properties.Count == 0)
            {
                return Array.Empty<Parameter>();
            }

            var result = new Parameter[analyticsEvent.Properties.Count];
            int index = 0;

            foreach (KeyValuePair<string, AnalyticsValue> property in
                     analyticsEvent.Properties)
            {
                AnalyticsValue value = property.Value;

                if (value.TryGetString(out string text))
                {
                    result[index++] = new Parameter(property.Key, text);
                }
                else if (value.TryGetBoolean(out bool boolean))
                {
                    result[index++] = new Parameter(
                        property.Key,
                        boolean ? 1L : 0L);
                }
                else if (value.TryGetInteger(out long integer))
                {
                    result[index++] = new Parameter(property.Key, integer);
                }
                else if (value.TryGetNumber(out double number))
                {
                    result[index++] = new Parameter(property.Key, number);
                }
                else
                {
                    throw new ArgumentException(
                        $"Firebase Analytics parameter '{property.Key}' " +
                        "has an unsupported value type.",
                        nameof(analyticsEvent));
                }
            }

            return result;
        }

        private void ThrowIfDisposed()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(
                    nameof(FirebaseAnalyticsProvider));
            }
        }
    }
}
