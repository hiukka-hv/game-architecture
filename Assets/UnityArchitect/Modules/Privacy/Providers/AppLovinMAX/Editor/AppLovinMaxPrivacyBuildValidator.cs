using System;
using AppLovinMax.Scripts.IntegrationManager.Editor;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

namespace UnityArchitect.Platforms.Unity.Privacy.AppLovinMAX.Editor
{
    internal static class AppLovinMaxPrivacySettingsValidation
    {
        public static bool TryValidate(
            bool consentFlowEnabled,
            string privacyPolicyUrl,
            string termsOfServiceUrl,
            out string error)
        {
            if (!consentFlowEnabled)
            {
                error =
                    "Enable MAX Terms and Privacy Policy Flow before using " +
                    "the AppLovin MAX Privacy provider.";
                return false;
            }

            if (!IsHttpsUrl(privacyPolicyUrl))
            {
                error =
                    "Privacy Policy URL is required and must be an " +
                    "absolute HTTPS URL.";
                return false;
            }

            if (!string.IsNullOrWhiteSpace(termsOfServiceUrl) &&
                !IsHttpsUrl(termsOfServiceUrl))
            {
                error =
                    "Terms of Service URL must be empty or an absolute " +
                    "HTTPS URL.";
                return false;
            }

            error = string.Empty;
            return true;
        }

        private static bool IsHttpsUrl(string value)
        {
            return !string.IsNullOrWhiteSpace(value) &&
                   Uri.TryCreate(
                       value.Trim(),
                       UriKind.Absolute,
                       out Uri uri) &&
                   string.Equals(
                       uri.Scheme,
                       Uri.UriSchemeHttps,
                       StringComparison.OrdinalIgnoreCase) &&
                   !string.IsNullOrWhiteSpace(uri.Host);
        }
    }

    internal sealed class AppLovinMaxPrivacyBuildValidator :
        IPreprocessBuildWithReport
    {
        public int callbackOrder => 0;

        public void OnPreprocessBuild(BuildReport report)
        {
            string providerTypeName = nameof(
                AppLovinMaxPrivacyConsentProviderFactoryAsset);
            string[] providerGuids = AssetDatabase.FindAssets(
                "t:" + providerTypeName);

            if (providerGuids.Length == 0)
            {
                return;
            }

            AppLovinInternalSettings settings =
                AppLovinInternalSettings.Instance;

            if (AppLovinMaxPrivacySettingsValidation.TryValidate(
                    settings.ConsentFlowEnabled,
                    settings.ConsentFlowPrivacyPolicyUrl,
                    settings.ConsentFlowTermsOfServiceUrl,
                    out string error))
            {
                return;
            }

            string providerPath = AssetDatabase.GUIDToAssetPath(
                providerGuids[0]);

            throw new BuildFailedException(
                $"AppLovin MAX Privacy configuration is invalid for " +
                $"provider '{providerPath}': {error} Select the provider " +
                "asset and apply valid MAX GDPR consent settings.");
        }
    }
}
