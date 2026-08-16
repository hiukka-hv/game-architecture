using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Systems.Advertising;

namespace UnityArchitect.Platforms.Unity.Advertising.Editor
{
    [CustomEditor(typeof(AdvertisingConfiguration))]
    public sealed class AdvertisingConfigurationEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            SerializedProperty catalog =
                serializedObject.FindProperty("catalog");
            SerializedProperty consentEnabled =
                serializedObject.FindProperty("consentEnabled");
            SerializedProperty primaryConsentProvider =
                serializedObject.FindProperty("primaryConsentProvider");
            SerializedProperty accessPolicyFactory =
                serializedObject.FindProperty("accessPolicyFactory");

            using (new EditorGUI.DisabledScope(true))
            {
                EditorGUILayout.ObjectField(
                    "Script",
                    MonoScript.FromScriptableObject(
                        (AdvertisingConfiguration)target),
                    typeof(MonoScript),
                    false);
            }

            using (new EditorGUI.DisabledScope(
                       EditorApplication.isPlayingOrWillChangePlaymode))
            {
                EditorGUILayout.PropertyField(
                    catalog,
                    new GUIContent("Catalog"));
                AdvertisingConfigurationEditorGUI.DrawConsentFields(
                    catalog,
                    consentEnabled,
                    primaryConsentProvider);
                EditorGUILayout.PropertyField(
                    accessPolicyFactory,
                    new GUIContent(
                        "Access Policy (Optional)",
                        "Optional global advertising gate. When empty, all configured placements remain eligible before their own show conditions are evaluated."));
            }

            if (serializedObject.ApplyModifiedProperties())
            {
                EditorUtility.SetDirty(target);
                AdvertisingConsentProviderEditorIntegrationRegistry
                    .Invalidate();
            }

            if (consentEnabled.boolValue &&
                primaryConsentProvider.objectReferenceValue is
                    UnityAdvertisingProviderFactoryAsset provider)
            {
                AdvertisingConsentProviderEditorIntegrationRegistry
                    .DrawStatus(provider);
            }
        }
    }

    internal static class AdvertisingConfigurationEditorGUI
    {
        public static void DrawConsentFields(
            SerializedProperty catalogProperty,
            SerializedProperty consentEnabled,
            SerializedProperty primaryConsentProvider)
        {
            var catalog = catalogProperty.objectReferenceValue as
                AdvertisingCatalog;
            var providers = new List<
                UnityAdvertisingProviderFactoryAsset>();
            var labels = new List<string>();

            if (catalog != null)
            {
                for (int index = 0;
                     index < catalog.Providers.Count;
                     index++)
                {
                    UnityAdvertisingProviderFactoryAsset provider =
                        catalog.Providers[index];

                    if (provider == null ||
                        !provider.SupportsAdvertisingConsent)
                    {
                        continue;
                    }

                    providers.Add(provider);
                    AdvertisingProviderAttribute metadata =
                        AdvertisingAdMetadata.GetProvider(
                            provider.GetType());
                    labels.Add(
                        $"{metadata?.DisplayName ?? provider.GetType().Name} — {provider.name}");
                }
            }

            int currentIndex = FindProviderIndex(
                providers,
                primaryConsentProvider.objectReferenceValue as
                    UnityAdvertisingProviderFactoryAsset);

            if (currentIndex < 0 &&
                primaryConsentProvider.objectReferenceValue != null)
            {
                primaryConsentProvider.objectReferenceValue = null;
            }

            if (providers.Count == 0)
            {
                consentEnabled.boolValue = false;
                primaryConsentProvider.objectReferenceValue = null;

                using (new EditorGUI.DisabledScope(true))
                {
                    EditorGUILayout.Toggle("Consent Enabled", false);
                }

                EditorGUILayout.HelpBox(
                    catalog == null
                        ? "Assign an Advertising Catalog before enabling Ads consent."
                        : catalog.Providers.Count == 0
                            ? "Add a provider to the Catalog before enabling Ads consent."
                            : "No provider in this Catalog supports Advertising consent.",
                    MessageType.Info);
                return;
            }

            bool wasEnabled = consentEnabled.boolValue;
            consentEnabled.boolValue = EditorGUILayout.Toggle(
                new GUIContent(
                    "Consent Enabled",
                    "Initializes Advertising through exactly one consent-capable provider from this Catalog."),
                consentEnabled.boolValue);

            if (!consentEnabled.boolValue)
            {
                return;
            }

            if (!wasEnabled || currentIndex < 0)
            {
                currentIndex = 0;
                primaryConsentProvider.objectReferenceValue = providers[0];
            }

            int selectedIndex = EditorGUILayout.Popup(
                new GUIContent(
                    "Primary Consent Provider",
                    "The only Catalog provider allowed to present Advertising consent UI."),
                currentIndex,
                labels.ToArray());
            selectedIndex = Mathf.Clamp(
                selectedIndex,
                0,
                providers.Count - 1);
            primaryConsentProvider.objectReferenceValue =
                providers[selectedIndex];
        }

        private static int FindProviderIndex(
            IReadOnlyList<UnityAdvertisingProviderFactoryAsset> providers,
            UnityAdvertisingProviderFactoryAsset selected)
        {
            for (int index = 0; index < providers.Count; index++)
            {
                if (ReferenceEquals(providers[index], selected))
                {
                    return index;
                }
            }

            return -1;
        }
    }
}
