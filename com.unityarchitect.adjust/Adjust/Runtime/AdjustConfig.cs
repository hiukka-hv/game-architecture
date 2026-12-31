using System;
using System.Collections.Generic;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Adjust
{
    /// <summary>Where Adjust records data: Sandbox while testing, Production for store builds.</summary>
    public enum AdjustBuildEnvironment
    {
        Sandbox,
        Production,
    }

    /// <summary>How much the Adjust SDK logs. Production allows only Warn and quieter.</summary>
    public enum AdjustSdkLogLevel
    {
        Verbose,
        Debug,
        Info,
        Warn,
        Error,
        Suppress,
    }

    /// <summary>
    /// The game's Adjust setup: app tokens, environment, the analytics events that become Adjust events, the ad
    /// revenue source of each ads provider and the purchase event. App and event tokens ship in the client, so they
    /// may live in this asset; never put an API secret here.
    /// </summary>
    [CreateAssetMenu(fileName = "AdjustConfig", menuName = "Unity Architect/Adjust/Config")]
    public sealed class AdjustConfig : ScriptableObject
    {
        [Serializable]
        public sealed class EventToken
        {
            [Tooltip("The analytics event name, as the game tracks it.")]
            public string eventName;

            [Tooltip("The Adjust event token from the dashboard.")]
            public string token;
        }

        [Serializable]
        public sealed class AdRevenueSource
        {
            [Tooltip("The ads provider key, as AdvertisingRevenue reports it (e.g. max, admob).")]
            public string providerKey;

            [Tooltip("The Adjust ad revenue source for it (e.g. applovin_max_sdk, admob_sdk).")]
            public string source;
        }

        [SerializeField] private string androidAppToken;
        [SerializeField] private string iosAppToken;
        [SerializeField] private AdjustBuildEnvironment environment = AdjustBuildEnvironment.Sandbox;
        [SerializeField] private AdjustSdkLogLevel logLevel = AdjustSdkLogLevel.Info;

        [SerializeField, Min(0), Tooltip("iOS: seconds Adjust waits for the ATT answer before its first session.")]
        private int attConsentWaitingSeconds;

        [SerializeField, Tooltip("iOS: ask the player for the tracking permission (ATT) before Adjust, analytics and " +
            "ads start. Needs a User Tracking Usage Description in the Adjust SDK settings (AdjustSettings).")]
        private bool requestTrackingPermission;

        [SerializeField, Min(1), Tooltip("iOS: seconds analytics and ads wait for the ATT answer before they start " +
            "without it.")]
        private int trackingPermissionTimeoutSeconds = 60;

        [SerializeField, Tooltip("Analytics events also sent to Adjust. Events not listed are not sent.")]
        private List<EventToken> eventTokens = new List<EventToken>();

        [SerializeField, Tooltip("The Adjust event token for purchase revenue, used by the Adjust purchase reporter.")]
        private string purchaseEventToken;

        [SerializeField]
        private List<AdRevenueSource> adRevenueSources = new List<AdRevenueSource>
        {
            new AdRevenueSource { providerKey = "applovin_max", source = "applovin_max_sdk" },
            new AdRevenueSource { providerKey = "admob", source = "admob_sdk" },
        };

        [SerializeField, Tooltip("Set attribution_id and ua_* user properties from the attribution Adjust reports.")]
        private bool attributionUserProperties = true;

        [SerializeField, Min(1), Tooltip("Attribution values are cut to this length (Firebase accepts 36).")]
        private int userPropertyValueLength = 36;

        /// <summary>The provider key the AppLovin MAX gateway reports ad revenue with.</summary>
        public const string MaxProviderKey = "applovin_max";

        private const string LegacyMaxProviderKey = "max";

        public string AppToken => Application.platform == RuntimePlatform.IPhonePlayer ? iosAppToken : androidAppToken;

        /// <summary>False while this platform's app token is empty; Adjust then stays off and the game runs.</summary>
        public bool HasAppToken => !string.IsNullOrEmpty(AppToken);

        public AdjustBuildEnvironment Environment => environment;
        public AdjustSdkLogLevel LogLevel => logLevel;
        public int AttConsentWaitingSeconds => attConsentWaitingSeconds;
        public bool RequestTrackingPermission => requestTrackingPermission;
        public int TrackingPermissionTimeoutSeconds => trackingPermissionTimeoutSeconds;
        public string PurchaseEventToken => purchaseEventToken;
        public bool AttributionUserProperties => attributionUserProperties;
        public int UserPropertyValueLength => userPropertyValueLength;

        /// <summary>The Adjust token of an analytics event; null when the event is not sent to Adjust.</summary>
        public string TokenOf(string eventName)
        {
            foreach (EventToken entry in eventTokens)
            {
                if (string.Equals(entry.eventName, eventName, StringComparison.Ordinal))
                {
                    return entry.token;
                }
            }

            return null;
        }

        // Older configs named the AppLovin MAX provider "max"; its gateway reports "applovin_max".
        private static string ProviderKeyOf(string key) =>
            string.Equals(key, LegacyMaxProviderKey, StringComparison.OrdinalIgnoreCase) ? MaxProviderKey : key;

        /// <summary>The Adjust ad revenue source of an ads provider; null when it has none.</summary>
        public string AdRevenueSourceOf(string providerKey)
        {
            foreach (AdRevenueSource entry in adRevenueSources)
            {
                if (string.Equals(ProviderKeyOf(entry.providerKey), ProviderKeyOf(providerKey),
                        StringComparison.OrdinalIgnoreCase))
                {
                    return entry.source;
                }
            }

            return null;
        }

        /// <summary>
        /// Throws when the settings cannot run: a token with spaces, a missing event token or a debug log level in
        /// Production. An empty app token is allowed, so a template or a new game runs before it has its tokens.
        /// </summary>
        public void Validate()
        {
            RejectSpaces(androidAppToken, "Android app token");
            RejectSpaces(iosAppToken, "iOS app token");
            if (environment == AdjustBuildEnvironment.Production && logLevel < AdjustSdkLogLevel.Warn)
            {
                throw new InvalidOperationException(
                    $"{name}: Production builds log at Warn or quieter; {logLevel} would log every event.");
            }

            var names = new HashSet<string>(StringComparer.Ordinal);
            foreach (EventToken entry in eventTokens)
            {
                RequireToken(entry?.eventName, "event name");
                RequireToken(entry.token, $"token of {entry.eventName}");
                if (!names.Add(entry.eventName))
                {
                    throw new InvalidOperationException($"{name} maps {entry.eventName} twice.");
                }
            }

            foreach (AdRevenueSource entry in adRevenueSources)
            {
                RequireToken(entry?.providerKey, "ads provider key");
                RequireToken(entry.source, $"ad revenue source of {entry.providerKey}");
            }
        }

        private void RejectSpaces(string value, string label)
        {
            if (!string.IsNullOrEmpty(value))
            {
                RequireToken(value, label);
            }
        }

        private void RequireToken(string value, string label)
        {
            if (string.IsNullOrWhiteSpace(value) || value.Trim() != value)
            {
                throw new InvalidOperationException($"{name}: the {label} is missing or has spaces.");
            }
        }

#if UNITY_EDITOR
        /// <summary>Creates settings in tests without an asset file.</summary>
        internal static AdjustConfig Create(
            string purchaseEventToken = null,
            params (string eventName, string token)[] events) =>
            Create("androidtoken", "iostoken", purchaseEventToken, events);

        /// <summary>Creates settings with the given app tokens in tests without an asset file.</summary>
        internal static AdjustConfig Create(string androidToken, string iosToken, string purchaseEventToken,
            params (string eventName, string token)[] events)
        {
            var settings = CreateInstance<AdjustConfig>();
            settings.androidAppToken = androidToken;
            settings.iosAppToken = iosToken;
            settings.purchaseEventToken = purchaseEventToken;
            foreach ((string eventName, string token) in events)
            {
                settings.eventTokens.Add(new EventToken { eventName = eventName, token = token });
            }

            return settings;
        }
#endif
    }
}
