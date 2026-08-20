using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using global::Firebase.Analytics;
using UnityArchitect.Systems.Analytics;
using FirebaseConsentStatus = global::Firebase.Analytics.ConsentStatus;
using FirebaseRuntimeHost =
    global::UnityArchitect.Platforms.Unity.Firebase.FirebaseRuntime;

namespace UnityArchitect.Platforms.Unity.Analytics.Firebase
{
    internal sealed class FirebaseAnalyticsProvider : IAnalyticsProvider
    {
        public const int MaximumEventNameLength = 40;
        public const int MaximumParameterNameLength = 40;
        public const int MaximumParameterCount = 25;
        public const int MaximumStringValueLength = 100;
        public const int MaximumUserPropertyCount = 25;
        public const int MaximumUserPropertyNameLength = 24;
        public const int MaximumUserPropertyValueLength = 36;

        private readonly HashSet<string> _activeUserPropertyNames =
            new HashSet<string>(StringComparer.Ordinal);

        private bool _initialized;
        private bool _firebaseInitialized;
        private bool _disposed;

        public void ValidateEvent(AnalyticsEvent analyticsEvent)
        {
            if (analyticsEvent == null)
            {
                throw new ArgumentNullException(nameof(analyticsEvent));
            }

            ValidateName(
                analyticsEvent.Name,
                MaximumEventNameLength,
                "event");

            if (analyticsEvent.Properties.Count > MaximumParameterCount)
            {
                throw new ArgumentException(
                    $"Firebase Analytics event '{analyticsEvent.Name}' has " +
                    $"{analyticsEvent.Properties.Count} parameters; the " +
                    $"maximum is {MaximumParameterCount}.",
                    nameof(analyticsEvent));
            }

            foreach (KeyValuePair<string, AnalyticsValue> property in
                     analyticsEvent.Properties)
            {
                ValidateName(
                    property.Key,
                    MaximumParameterNameLength,
                    "parameter");

                if (property.Value.TryGetString(out string value) &&
                    value.Length > MaximumStringValueLength)
                {
                    throw new ArgumentException(
                        $"Firebase Analytics parameter '{property.Key}' " +
                        $"exceeds {MaximumStringValueLength} characters.",
                        nameof(analyticsEvent));
                }
            }
        }

        public void ValidateUserProperty(AnalyticsUserProperty property)
        {
            ValidateUserPropertyDefinition(property);
        }

        internal static void ValidateUserPropertyDefinition(
            AnalyticsUserProperty property)
        {
            ValidateUserPropertyName(property.Name);

            if (!property.HasValue)
            {
                return;
            }

            string value = property.Value.ToString();
            if (string.IsNullOrEmpty(value) ||
                value.Length > MaximumUserPropertyValueLength)
            {
                throw new ArgumentException(
                    $"Firebase Analytics User Property '{property.Name}' " +
                    $"must have a value between 1 and " +
                    $"{MaximumUserPropertyValueLength} characters.");
            }
        }

        public async Task InitializeAsync(
            bool collectionEnabled,
            CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();

            if (_initialized)
            {
                await SetCollectionEnabledAsync(
                        collectionEnabled,
                        cancellationToken)
                    .ConfigureAwait(false);
                return;
            }

            _initialized = true;

            if (!collectionEnabled)
            {
                return;
            }

            try
            {
                await SetCollectionEnabledAsync(
                        enabled: true,
                        cancellationToken)
                    .ConfigureAwait(false);
            }
            catch
            {
                _initialized = false;
                throw;
            }
        }

        public async Task SetCollectionEnabledAsync(
            bool enabled,
            CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();

            if (!_initialized)
            {
                throw new InvalidOperationException(
                    "Firebase Analytics provider is not initialized.");
            }

            if (!enabled)
            {
                if (!_firebaseInitialized)
                {
                    return;
                }

                await UniTask.SwitchToMainThread(cancellationToken);
                FirebaseAnalytics.SetAnalyticsCollectionEnabled(false);
                ApplyConsent(enabled: false);
                return;
            }

            await EnsureFirebaseInitializedAsync(cancellationToken)
                .ConfigureAwait(false);
            await UniTask.SwitchToMainThread(cancellationToken);
            ApplyConsent(enabled: true);
            FirebaseAnalytics.SetAnalyticsCollectionEnabled(true);
        }

        public async Task SendBatchAsync(
            IReadOnlyList<AnalyticsEvent> events,
            CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();

            if (!_initialized || !_firebaseInitialized)
            {
                throw new InvalidOperationException(
                    "Firebase Analytics collection is not initialized.");
            }

            if (events == null)
            {
                throw new ArgumentNullException(nameof(events));
            }

            await UniTask.SwitchToMainThread(cancellationToken);

            for (int index = 0; index < events.Count; index++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                AnalyticsEvent analyticsEvent = events[index]
                    ?? throw new ArgumentException(
                        $"Analytics event at index {index} is missing.",
                        nameof(events));
                ValidateEvent(analyticsEvent);
                FirebaseAnalytics.LogEvent(
                    analyticsEvent.Name,
                    CreateParameters(analyticsEvent));
            }
        }

        public async Task ApplyUserPropertiesAsync(
            IReadOnlyList<AnalyticsUserProperty> properties,
            CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();

            if (!_initialized || !_firebaseInitialized)
            {
                throw new InvalidOperationException(
                    "Firebase Analytics collection is not initialized.");
            }

            if (properties == null)
            {
                throw new ArgumentNullException(nameof(properties));
            }

            var resultingNames = new HashSet<string>(
                _activeUserPropertyNames,
                StringComparer.Ordinal);

            for (int index = 0; index < properties.Count; index++)
            {
                AnalyticsUserProperty property = properties[index];
                ValidateUserProperty(property);

                if (property.HasValue)
                {
                    resultingNames.Add(property.Name);
                }
                else
                {
                    resultingNames.Remove(property.Name);
                }
            }

            if (resultingNames.Count > MaximumUserPropertyCount)
            {
                throw new InvalidOperationException(
                    $"Firebase Analytics supports at most " +
                    $"{MaximumUserPropertyCount} active User Properties.");
            }

            await UniTask.SwitchToMainThread(cancellationToken);

            for (int index = 0; index < properties.Count; index++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                AnalyticsUserProperty property = properties[index];
                FirebaseAnalytics.SetUserProperty(
                    property.Name,
                    property.HasValue
                        ? property.Value.ToString()
                        : null);
            }

            _activeUserPropertyNames.Clear();
            _activeUserPropertyNames.UnionWith(resultingNames);
        }

        public Task FlushAsync(
            CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();
            cancellationToken.ThrowIfCancellationRequested();

            // Firebase owns disk buffering, upload scheduling, and retry.
            return Task.CompletedTask;
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            if (_firebaseInitialized)
            {
                try
                {
                    FirebaseAnalytics.SetAnalyticsCollectionEnabled(false);
                    ApplyConsent(enabled: false);
                }
                catch
                {
                    // Shutdown must remain idempotent if the native SDK is gone.
                }
            }

            _initialized = false;
            _firebaseInitialized = false;
            _disposed = true;
        }

        private async Task EnsureFirebaseInitializedAsync(
            CancellationToken cancellationToken)
        {
            if (_firebaseInitialized)
            {
                return;
            }

            await FirebaseRuntimeHost.InitializeAsync(cancellationToken)
                .ConfigureAwait(false);
            await UniTask.SwitchToMainThread(cancellationToken);
            FirebaseAnalytics.SetAnalyticsCollectionEnabled(false);
            ApplyConsent(enabled: false);
            _firebaseInitialized = true;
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

        private static void ApplyConsent(bool enabled)
        {
            FirebaseConsentStatus analyticsStatus = enabled
                ? FirebaseConsentStatus.Granted
                : FirebaseConsentStatus.Denied;
            var consent = new Dictionary<ConsentType, FirebaseConsentStatus>
            {
                [ConsentType.AnalyticsStorage] = analyticsStatus
            };
            FirebaseAnalytics.SetConsent(consent);
        }

        private static void ValidateName(
            string value,
            int maximumLength,
            string label)
        {
            if (string.IsNullOrWhiteSpace(value) ||
                value.Length > maximumLength ||
                !IsAsciiLetter(value[0]))
            {
                throw new ArgumentException(
                    $"Firebase Analytics {label} name '{value}' must start " +
                    $"with an ASCII letter and contain 1-{maximumLength} " +
                    "characters.");
            }

            for (int index = 1; index < value.Length; index++)
            {
                char character = value[index];

                if (!IsAsciiLetter(character) &&
                    !char.IsDigit(character) &&
                    character != '_')
                {
                    throw new ArgumentException(
                        $"Firebase Analytics {label} name '{value}' may " +
                        "contain only ASCII letters, digits, and underscores.");
                }
            }

            if (value.StartsWith("firebase_", StringComparison.OrdinalIgnoreCase) ||
                value.StartsWith("google_", StringComparison.OrdinalIgnoreCase) ||
                value.StartsWith("ga_", StringComparison.OrdinalIgnoreCase))
            {
                throw new ArgumentException(
                    $"Firebase Analytics {label} name '{value}' uses a " +
                    "reserved prefix.");
            }
        }

        internal static void ValidateUserPropertyName(string value)
        {
            ValidateName(
                value,
                MaximumUserPropertyNameLength,
                "User Property");

            if (string.Equals(value, "age", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(
                    value,
                    "gender",
                    StringComparison.OrdinalIgnoreCase) ||
                string.Equals(
                    value,
                    "interest",
                    StringComparison.OrdinalIgnoreCase))
            {
                throw new ArgumentException(
                    $"Firebase Analytics User Property name '{value}' is " +
                    "reserved by Google.");
            }
        }

        private static bool IsAsciiLetter(char value)
        {
            return value >= 'A' && value <= 'Z' ||
                   value >= 'a' && value <= 'z';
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
