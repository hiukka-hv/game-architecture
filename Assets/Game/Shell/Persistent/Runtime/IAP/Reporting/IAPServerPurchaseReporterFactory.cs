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

        [SerializeField, Tooltip("The server address, such as https://host:3009, shared by both stores; the store " +
            "path below is added to it. Used when the Endpoint key is not set in Remote Config.")]
        private string endpoint = string.Empty;

        [SerializeField, Tooltip("Added to the endpoint for Google Play receipts.")]
        private string googlePlayPath = "/api/validateGooglePlayReceipt";

        [SerializeField, Tooltip("Added to the endpoint for App Store receipts.")]
        private string appStorePath = "/api/validateAppStoreReceipt";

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
        [Tooltip("Replaces the endpoint, one server address for both stores; each store's path is still added.")]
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
                () => ReadCurrentSettings(services.GetService<IRemoteConfigService>(), appStore),
                () => services.GetService<IIAPDeviceIdSource>() ?? UnityIAPDeviceIdSource.Instance,
                CreateFormat(appStore, Application.isEditor),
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

        /// <summary>The settings now, marked pending while a key can still get its first remote value.</summary>
        internal IAPServerReportSettings ReadCurrentSettings(IRemoteConfigService service, bool appStore)
        {
            if (!(service?.Current is RemoteConfigSnapshot remote))
            {
                return ReadSettings(null, appStore);
            }

            IAPServerReportSettings settings = ReadSettings(remote.TryGetValue, appStore);
            bool usesKeys = !string.IsNullOrWhiteSpace(enabledKey) || !string.IsNullOrWhiteSpace(endpointKey);
            bool isPending = usesKeys && service.HasRemoteSource && remote.Origin == RemoteConfigOrigin.Defaults;
            return new IAPServerReportSettings(settings.Enabled, settings.Endpoint, settings.ApiKeyHeader,
                settings.ApiKey, isPending);
        }

        /// <summary>The settings for one report: a Remote Config value that is set wins over the field.</summary>
        public IAPServerReportSettings ReadSettings(RemoteValueLookup remote, bool appStore)
        {
            bool sends = enabled;
            if (TryGet(remote, enabledKey, out RemoteConfigValue value) && value.TryGetBoolean(out bool remoteOn))
            {
                sends = remoteOn;
            }

            string address = Join(Text(remote, endpointKey, endpoint), appStore ? appStorePath : googlePlayPath);
            return new IAPServerReportSettings(sends, address, apiKeyHeader, Text(remote, apiKeyKey, apiKey));
        }

        // The server address and the store path, with one slash between; no address gives none.
        private static string Join(string address, string path)
        {
            if (string.IsNullOrWhiteSpace(address))
            {
                return string.Empty;
            }

            string trimmed = address.Trim().TrimEnd('/');
            return string.IsNullOrWhiteSpace(path) ? trimmed : trimmed + "/" + path.Trim().TrimStart('/');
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
        public static IAPServerPurchaseReporterFactory Create(bool enabled, string endpoint,
            string enabledKey = "", string endpointKey = "")
        {
            var factory = CreateInstance<IAPServerPurchaseReporterFactory>();
            factory.enabled = enabled;
            factory.endpoint = endpoint;
            factory.enabledKey = enabledKey;
            factory.endpointKey = endpointKey;
            factory.hideFlags = HideFlags.DontSave;
            return factory;
        }
#endif
    }
}
