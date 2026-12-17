using System;
using UnityEngine;
using UnityEngine.Serialization;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.IAP;
using UnityArchitect.Platforms.Unity.RemoteConfig;
using UnityArchitect.Systems.IAP;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.RemoteConfig;

namespace Game.Persistent.IAP
{
    /// <summary>Reads one Remote Config value; false when the key has none.</summary>
    public delegate bool RemoteValueLookup(string key, out RemoteConfigValue value);

    /// <summary>
    /// Sends every new purchase to the game's server (<see cref="IAPServerPurchaseReporter"/>). Each value can come
    /// from Remote Config: a key that is set wins over the field, read again for every report. Device ids come from
    /// the registered <see cref="IIAPDeviceIdSource"/> (the Adjust Services installer adds the Adjust and advertising
    /// ids), else from Unity. Derive it and override <see cref="CreateFormat"/> for another server contract.
    /// The API key ships with the game: treat it as an app identifier, never as a secret.
    /// </summary>
    [CreateAssetMenu(fileName = "IAPServerPurchaseReporter", menuName = "Game/IAP/Server Purchase Reporter")]
    public class IAPServerPurchaseReporterFactory : IAPPurchaseReporterFactoryAsset
    {
        [SerializeField, Tooltip("Sends purchases when the Enabled key is not set in Remote Config.")]
        private bool enabled = true;

        [SerializeField, Tooltip("Google Play receipts go here.")]
        private string androidEndpoint = string.Empty;

        [SerializeField, Tooltip("App Store receipts go here.")]
        private string iosEndpoint = string.Empty;

        [SerializeField]
        private string apiKeyHeader = "x-api-key";

        [SerializeField, Tooltip("Sent in the API key header; leave empty to send none. It ships with the game.")]
        private string apiKey = string.Empty;

        [SerializeField, Min(1f)]
        private float timeoutSeconds = 15f;

        [Header("Remote Config keys (optional)")]
        [SerializeField, RemoteConfigKey(RemoteConfigValueType.Boolean)]
        private string enabledKey = string.Empty;

        [SerializeField, RemoteConfigKey(RemoteConfigValueType.String), FormerlySerializedAs("androidEndpointKey")]
        [Tooltip("One key for both platforms: give it Android and iOS provider keys in the Remote Config asset, or a " +
            "platform condition in the console, for a different endpoint per platform.")]
        private string endpointKey = string.Empty;

        [SerializeField, RemoteConfigKey(RemoteConfigValueType.String)]
        private string apiKeyKey = string.Empty;

        public override IIAPPurchaseReporter CreateReporter(IServiceProvider services)
        {
            if (services == null)
            {
                throw new ArgumentNullException(nameof(services));
            }

            Validate();
            bool appStore = IsAppStore();
            return new IAPServerPurchaseReporter(
                () => ReadSettings(services.GetService<IRemoteConfigService>()?.Current is RemoteConfigSnapshot remote
                    ? remote.TryGetValue
                    : (RemoteValueLookup)null, appStore),
                () => services.GetService<IIAPDeviceIdSource>() ?? UnityIAPDeviceIdSource.Instance,
                CreateFormat(appStore, Application.isEditor || Debug.isDebugBuild),
                new UnityWebRequestIAPServerTransport(),
                TimeSpan.FromSeconds(timeoutSeconds),
                services.GetRequiredService<ILogService>());
        }

        public override void Validate()
        {
            if (string.IsNullOrWhiteSpace(apiKeyHeader) && !string.IsNullOrWhiteSpace(apiKey))
            {
                throw new InvalidOperationException($"{name}: an API key needs an API key header.");
            }
        }

        /// <summary>The request body and answer of the server; the receipt contract by default.</summary>
        protected virtual IIAPServerReportFormat CreateFormat(bool appStore, bool test)
        {
            return new IAPServerReceiptFormat(appStore, test);
        }

        /// <summary>The settings for one report: a Remote Config value that is set wins over the field.</summary>
        public IAPServerReportSettings ReadSettings(RemoteValueLookup remote, bool appStore)
        {
            bool sends = enabled;
            if (TryGet(remote, enabledKey, out RemoteConfigValue value) && value.TryGetBoolean(out bool remoteOn))
            {
                sends = remoteOn;
            }

            string endpoint = Text(remote, endpointKey, appStore ? iosEndpoint : androidEndpoint);
            return new IAPServerReportSettings(sends, endpoint, apiKeyHeader, Text(remote, apiKeyKey, apiKey));
        }

        private static string Text(RemoteValueLookup remote, string key, string fallback)
        {
            return TryGet(remote, key, out RemoteConfigValue value) && value.TryGetString(out string text) &&
                   !string.IsNullOrWhiteSpace(text)
                ? text
                : fallback;
        }

        private static bool TryGet(RemoteValueLookup remote, string key, out RemoteConfigValue value)
        {
            value = default;
            return remote != null && !string.IsNullOrWhiteSpace(key) && remote(key.Trim(), out value);
        }

        private static bool IsAppStore()
        {
#if UNITY_IOS
            return true;
#else
            return false;
#endif
        }

#if UNITY_EDITOR
        /// <summary>Builds a factory in memory for tests and tools; keys are Remote Config keys or empty.</summary>
        public static IAPServerPurchaseReporterFactory Create(bool enabled, string androidEndpoint, string iosEndpoint,
            string enabledKey = "", string endpointKey = "")
        {
            var factory = CreateInstance<IAPServerPurchaseReporterFactory>();
            factory.enabled = enabled;
            factory.androidEndpoint = androidEndpoint;
            factory.iosEndpoint = iosEndpoint;
            factory.enabledKey = enabledKey;
            factory.endpointKey = endpointKey;
            factory.hideFlags = HideFlags.DontSave;
            return factory;
        }
#endif
    }
}
