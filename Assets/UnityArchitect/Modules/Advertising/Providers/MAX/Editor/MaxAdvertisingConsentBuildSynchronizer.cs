using System;
using System.IO;
using AppLovinMax.Scripts.IntegrationManager.Editor;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Advertising;

namespace UnityArchitect.Platforms.Unity.Advertising.MAX.Editor
{
    internal sealed class MaxAdvertisingConsentBuildSynchronizer :
        IPreprocessBuildWithReport
    {
        private const string SettingsPath =
            "ProjectSettings/AppLovinInternalSettings.json";

        internal static event Action Synchronized;

        public int callbackOrder => -100;

        public void OnPreprocessBuild(BuildReport report)
        {
            Synchronize();

            MaxAdvertisingProviderFactoryAsset provider =
                FindSelectedProvider();

            if (provider != null &&
                !TryValidateProvider(provider, out string providerError))
            {
                throw new BuildFailedException(providerError);
            }

            if (!TryValidateMirror(out string error))
            {
                throw new BuildFailedException(error);
            }
        }

        internal static void Synchronize()
        {
            MaxAdvertisingProviderFactoryAsset provider =
                FindSelectedProvider();
            bool enabled = provider != null;
            string privacyPolicyUrl = enabled
                ? provider.PrivacyPolicyUrl
                : string.Empty;
            string termsOfServiceUrl = enabled
                ? provider.TermsOfServiceUrl
                : string.Empty;
            bool showTermsAlert =
                enabled && provider.ShowTermsAndPrivacyPolicyAlertInGdpr;
            MaxSdkBase.ConsentFlowUserGeography debugGeography = enabled
                ? provider.DebugGeography
                : default;

            AppLovinInternalSettings settings =
                AppLovinInternalSettings.Instance;
            bool needsWrite =
                settings.ConsentFlowEnabled != enabled ||
                !string.Equals(
                    settings.ConsentFlowPrivacyPolicyUrl,
                    privacyPolicyUrl,
                    StringComparison.Ordinal) ||
                !string.Equals(
                    settings.ConsentFlowTermsOfServiceUrl,
                    termsOfServiceUrl,
                    StringComparison.Ordinal) ||
                settings.ShouldShowTermsAndPrivacyPolicyAlertInGDPR !=
                showTermsAlert ||
                settings.DebugUserGeography != debugGeography;

            if (needsWrite)
            {
                AttSettingsSnapshot att =
                    AttSettingsSnapshot.Capture(settings);

                settings.ConsentFlowEnabled = enabled;
                settings.ConsentFlowPrivacyPolicyUrl = privacyPolicyUrl;
                settings.ConsentFlowTermsOfServiceUrl = termsOfServiceUrl;
                settings.ShouldShowTermsAndPrivacyPolicyAlertInGDPR =
                    showTermsAlert;
                settings.DebugUserGeography = debugGeography;

                att.Restore(settings);
                settings.Save();

                if (!att.Matches(settings))
                {
                    throw new InvalidOperationException(
                        "MAX consent synchronization changed ATT settings. " +
                        "The generated mirror was not accepted.");
                }
            }

            if (!TryValidateMirror(provider, out string mirrorError))
            {
                throw new InvalidOperationException(mirrorError);
            }

            NotifySynchronized();
        }

        internal static bool TryGetSynchronizationStatus(
            MaxAdvertisingProviderFactoryAsset inspectedProvider,
            out bool isSelected,
            out string message)
        {
            MaxAdvertisingProviderFactoryAsset selectedProvider =
                FindSelectedProvider();
            isSelected = inspectedProvider != null &&
                         ReferenceEquals(
                             selectedProvider,
                             inspectedProvider);

            if (selectedProvider != null &&
                !TryValidateProvider(selectedProvider, out message))
            {
                return false;
            }

            if (!TryValidateMirror(selectedProvider, out message))
            {
                return false;
            }

            message = isSelected
                ? "MAX is the active Advertising Consent provider and its SDK settings are synchronized."
                : selectedProvider == null
                    ? "MAX Consent Flow is disabled and its SDK settings are synchronized."
                    : "Another MAX provider asset owns consent; its SDK settings are synchronized.";
            return true;
        }

        internal static bool IsSelected(
            MaxAdvertisingProviderFactoryAsset provider)
        {
            return provider != null &&
                   ReferenceEquals(FindSelectedProvider(), provider);
        }

        internal static bool TryValidateProvider(
            MaxAdvertisingProviderFactoryAsset provider,
            out string error)
        {
            if (provider == null)
            {
                error = "The selected MAX Advertising provider is missing.";
                return false;
            }

            if (!IsHttpsUrl(provider.PrivacyPolicyUrl))
            {
                error =
                    "Privacy Policy URL is required and must be an " +
                    "absolute HTTPS URL.";
                return false;
            }

            if (!string.IsNullOrWhiteSpace(provider.TermsOfServiceUrl) &&
                !IsHttpsUrl(provider.TermsOfServiceUrl))
            {
                error =
                    "Terms of Service URL must be empty or an absolute " +
                    "HTTPS URL.";
                return false;
            }

            error = string.Empty;
            return true;
        }

        private static MaxAdvertisingProviderFactoryAsset
            FindSelectedProvider()
        {
            string[] guids = AssetDatabase.FindAssets(
                "t:AdvertisingConfiguration");

            if (guids.Length == 0)
            {
                return null;
            }

            if (guids.Length > 1)
            {
                throw new InvalidOperationException(
                    "Multiple AdvertisingConfiguration assets were found. " +
                    "Keep exactly one project configuration before synchronizing MAX consent.");
            }

            string path = AssetDatabase.GUIDToAssetPath(guids[0]);
            ScriptableObject configuration =
                AssetDatabase.LoadAssetAtPath<ScriptableObject>(path);
            var serialized = new SerializedObject(configuration);
            SerializedProperty enabled = serialized.FindProperty(
                "consentEnabled");
            SerializedProperty primary = serialized.FindProperty(
                "primaryConsentProvider");

            if (enabled == null || primary == null)
            {
                throw new InvalidOperationException(
                    $"AdvertisingConfiguration '{path}' does not expose " +
                    "the expected consent settings.");
            }

            if (!enabled.boolValue)
            {
                return null;
            }

            return primary.objectReferenceValue as
                MaxAdvertisingProviderFactoryAsset;
        }

        private static bool TryValidateMirror(out string error)
        {
            MaxAdvertisingProviderFactoryAsset provider =
                FindSelectedProvider();
            return TryValidateMirror(provider, out error);
        }

        private static bool TryValidateMirror(
            MaxAdvertisingProviderFactoryAsset provider,
            out string error)
        {
            bool expectedEnabled = provider != null;
            string projectRoot = Path.GetDirectoryName(Application.dataPath);
            string fullPath = Path.Combine(projectRoot, SettingsPath);

            if (!File.Exists(fullPath))
            {
                error = $"MAX generated settings mirror is missing: {SettingsPath}.";
                return false;
            }

            MaxSettingsMirror mirror = JsonUtility.FromJson<MaxSettingsMirror>(
                File.ReadAllText(fullPath));

            if (mirror == null ||
                mirror.consentFlowEnabled != expectedEnabled)
            {
                error =
                    "MAX generated settings mirror does not match the " +
                    "active Advertising Consent provider.";
                return false;
            }

            if (expectedEnabled &&
                (!string.Equals(
                    mirror.consentFlowPrivacyPolicyUrl,
                    provider.PrivacyPolicyUrl,
                    StringComparison.Ordinal) ||
                 !string.Equals(
                    mirror.consentFlowTermsOfServiceUrl,
                    provider.TermsOfServiceUrl,
                    StringComparison.Ordinal) ||
                 mirror.shouldShowTermsAndPrivacyPolicyAlertInGDPR !=
                 provider.ShowTermsAndPrivacyPolicyAlertInGdpr ||
                 mirror.debugUserGeography != (int)provider.DebugGeography))
            {
                error =
                    "MAX generated settings mirror differs from the " +
                    "selected provider asset.";
                return false;
            }

            error = string.Empty;
            return true;
        }

        private static bool IsHttpsUrl(string value)
        {
            return !string.IsNullOrWhiteSpace(value) &&
                   Uri.TryCreate(value.Trim(), UriKind.Absolute, out Uri uri) &&
                   string.Equals(
                       uri.Scheme,
                       Uri.UriSchemeHttps,
                       StringComparison.OrdinalIgnoreCase) &&
                   !string.IsNullOrWhiteSpace(uri.Host);
        }

        private static void NotifySynchronized()
        {
            Action handlers = Synchronized;

            if (handlers == null)
            {
                return;
            }

            Delegate[] invocationList = handlers.GetInvocationList();

            for (int index = 0; index < invocationList.Length; index++)
            {
                try
                {
                    ((Action)invocationList[index]).Invoke();
                }
                catch (Exception exception)
                {
                    Debug.LogException(exception);
                }
            }
        }

        [Serializable]
        private sealed class MaxSettingsMirror
        {
            public bool consentFlowEnabled = false;
            public string consentFlowPrivacyPolicyUrl = string.Empty;
            public string consentFlowTermsOfServiceUrl = string.Empty;
            public bool shouldShowTermsAndPrivacyPolicyAlertInGDPR = false;
            public int debugUserGeography = 0;
        }

        private readonly struct AttSettingsSnapshot
        {
            private readonly bool _overrideDescriptions;
            private readonly bool _localizationEnabled;
            private readonly string _en;
            private readonly string _de;
            private readonly string _es;
            private readonly string _fr;
            private readonly string _ja;
            private readonly string _ko;
            private readonly string _zhHans;
            private readonly string _zhHant;

            private AttSettingsSnapshot(AppLovinInternalSettings settings)
            {
                _overrideDescriptions =
                    settings.OverrideDefaultUserTrackingUsageDescriptions;
                _localizationEnabled =
                    settings.UserTrackingUsageLocalizationEnabled;
                _en = settings.UserTrackingUsageDescriptionEn;
                _de = settings.UserTrackingUsageDescriptionDe;
                _es = settings.UserTrackingUsageDescriptionEs;
                _fr = settings.UserTrackingUsageDescriptionFr;
                _ja = settings.UserTrackingUsageDescriptionJa;
                _ko = settings.UserTrackingUsageDescriptionKo;
                _zhHans = settings.UserTrackingUsageDescriptionZhHans;
                _zhHant = settings.UserTrackingUsageDescriptionZhHant;
            }

            public static AttSettingsSnapshot Capture(
                AppLovinInternalSettings settings)
            {
                return new AttSettingsSnapshot(settings);
            }

            public void Restore(AppLovinInternalSettings settings)
            {
                settings.OverrideDefaultUserTrackingUsageDescriptions =
                    _overrideDescriptions;
                settings.UserTrackingUsageLocalizationEnabled =
                    _localizationEnabled;
                settings.UserTrackingUsageDescriptionEn = _en;
                settings.UserTrackingUsageDescriptionDe = _de;
                settings.UserTrackingUsageDescriptionEs = _es;
                settings.UserTrackingUsageDescriptionFr = _fr;
                settings.UserTrackingUsageDescriptionJa = _ja;
                settings.UserTrackingUsageDescriptionKo = _ko;
                settings.UserTrackingUsageDescriptionZhHans = _zhHans;
                settings.UserTrackingUsageDescriptionZhHant = _zhHant;
            }

            public bool Matches(AppLovinInternalSettings settings)
            {
                return settings.OverrideDefaultUserTrackingUsageDescriptions ==
                       _overrideDescriptions &&
                       settings.UserTrackingUsageLocalizationEnabled ==
                       _localizationEnabled &&
                       string.Equals(settings.UserTrackingUsageDescriptionEn, _en, StringComparison.Ordinal) &&
                       string.Equals(settings.UserTrackingUsageDescriptionDe, _de, StringComparison.Ordinal) &&
                       string.Equals(settings.UserTrackingUsageDescriptionEs, _es, StringComparison.Ordinal) &&
                       string.Equals(settings.UserTrackingUsageDescriptionFr, _fr, StringComparison.Ordinal) &&
                       string.Equals(settings.UserTrackingUsageDescriptionJa, _ja, StringComparison.Ordinal) &&
                       string.Equals(settings.UserTrackingUsageDescriptionKo, _ko, StringComparison.Ordinal) &&
                       string.Equals(settings.UserTrackingUsageDescriptionZhHans, _zhHans, StringComparison.Ordinal) &&
                       string.Equals(settings.UserTrackingUsageDescriptionZhHant, _zhHant, StringComparison.Ordinal);
            }
        }
    }

    [InitializeOnLoad]
    internal static class MaxAdvertisingConsentStartupSynchronizer
    {
        static MaxAdvertisingConsentStartupSynchronizer()
        {
            EditorApplication.update += SynchronizeWhenEditorIsReady;
        }

        private static void SynchronizeWhenEditorIsReady()
        {
            if (EditorApplication.isCompiling ||
                EditorApplication.isUpdating ||
                EditorApplication.isPlayingOrWillChangePlaymode)
            {
                return;
            }

            EditorApplication.update -= SynchronizeWhenEditorIsReady;

            try
            {
                MaxAdvertisingConsentBuildSynchronizer.Synchronize();
            }
            catch (Exception exception)
            {
                Debug.LogError(
                    "MAX Advertising consent settings could not be " +
                    $"synchronized after reload: {exception.Message}");
            }
        }
    }

    internal sealed class MaxAdvertisingConsentAssetSaveProcessor :
        AssetModificationProcessor
    {
        private static string[] OnWillSaveAssets(string[] paths)
        {
            for (int index = 0; index < paths.Length; index++)
            {
                string path = paths[index];
                Type type = AssetDatabase.GetMainAssetTypeAtPath(path);

                if (type == typeof(AdvertisingConfiguration) ||
                    type == typeof(MaxAdvertisingProviderFactoryAsset))
                {
                    MaxAdvertisingConsentBuildSynchronizer.Synchronize();
                    break;
                }
            }

            return paths;
        }
    }
}
