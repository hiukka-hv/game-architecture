using System;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Advertising.Editor;

namespace UnityArchitect.Platforms.Unity.Advertising.AdMob.Editor
{
    public sealed class AdMobAdvertisingConsentEditorIntegration :
        IAdvertisingConsentProviderEditorIntegration
    {
        private const string SettingsAssetPath =
            "Assets/GoogleMobileAds/Resources/GoogleMobileAdsSettings.asset";
        private const string SettingsMenu =
            "Assets/Google Mobile Ads/Settings...";

        public Type ProviderType =>
            typeof(AdMobAdvertisingProviderFactoryAsset);

        public AdvertisingConsentProviderEditorStatus GetStatus(
            UnityAdvertisingProviderFactoryAsset provider)
        {
            RequireProvider(provider);
            UnityEngine.Object settings = AssetDatabase.LoadMainAssetAtPath(
                SettingsAssetPath);

            if (settings == null)
            {
                return Missing(
                    "Google Mobile Ads Settings has not been created. " +
                    "Open the official settings and enter both App IDs.");
            }

            var serialized = new SerializedObject(settings);
            SerializedProperty android = serialized.FindProperty(
                "adMobAndroidAppId");
            SerializedProperty ios = serialized.FindProperty(
                "adMobIOSAppId");

            if (android == null || ios == null)
            {
                return Missing(
                    "Google Mobile Ads Settings does not expose the expected " +
                    "Android and iOS App ID fields. Reimport SDK 11.3.0.");
            }

            bool androidReady = IsAppId(android.stringValue);
            bool iosReady = IsAppId(ios.stringValue);
            if (!androidReady || !iosReady)
            {
                string missing = !androidReady && !iosReady
                    ? "Android and iOS App IDs are missing or invalid."
                    : !androidReady
                        ? "Android App ID is missing or invalid."
                        : "iOS App ID is missing or invalid.";
                return Missing(
                    $"Google Mobile Ads: Setup required\n{missing}");
            }

            return new AdvertisingConsentProviderEditorStatus(
                true,
                "Google Mobile Ads: App IDs configured");
        }

        public void Repair(
            UnityAdvertisingProviderFactoryAsset provider)
        {
            RequireProvider(provider);

            if (!EditorApplication.ExecuteMenuItem(SettingsMenu))
            {
                throw new InvalidOperationException(
                    "Google Mobile Ads Settings could not be opened. " +
                    "Verify com.google.ads.mobile 11.3.0 is installed.");
            }
        }

        private static AdvertisingConsentProviderEditorStatus Missing(
            string message) =>
            new(
                false,
                message,
                true,
                "Open Google Mobile Ads Settings");

        private static bool IsAppId(string value)
        {
            string normalized = value?.Trim();
            return !string.IsNullOrEmpty(normalized) &&
                   normalized.StartsWith(
                       "ca-app-pub-",
                       StringComparison.Ordinal) &&
                   normalized.Contains("~");
        }

        private static AdMobAdvertisingProviderFactoryAsset RequireProvider(
            UnityAdvertisingProviderFactoryAsset provider)
        {
            return provider as AdMobAdvertisingProviderFactoryAsset
                ?? throw new ArgumentException(
                    "AdMob Editor integration requires an AdMob provider asset.",
                    nameof(provider));
        }
    }
}
