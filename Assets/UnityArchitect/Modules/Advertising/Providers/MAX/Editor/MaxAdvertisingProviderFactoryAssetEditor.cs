using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;

namespace UnityArchitect.Platforms.Unity.Advertising.MAX.Editor
{
    [CustomEditor(typeof(MaxAdvertisingProviderFactoryAsset))]
    public sealed class MaxAdvertisingProviderFactoryAssetEditor :
        UnityEditor.Editor
    {
        private const string SetupGuideUrl =
            "https://support.applovin.com/en/max/unity/overview/" +
            "terms-and-privacy-policy-flow";

        private SerializedProperty _privacyPolicyUrl;
        private SerializedProperty _termsOfServiceUrl;
        private SerializedProperty _showTermsAlertInGdpr;
        private SerializedProperty _debugGeography;
        private bool _sdkSettingsSynchronized;
        private bool _isSelectedConsentProvider;
        private string _synchronizationMessage = string.Empty;

        private void OnEnable()
        {
            MaxAdvertisingConsentBuildSynchronizer.Synchronized +=
                HandleSynchronizationCompleted;
            _privacyPolicyUrl = serializedObject.FindProperty(
                "privacyPolicyUrl");
            _termsOfServiceUrl = serializedObject.FindProperty(
                "termsOfServiceUrl");
            _showTermsAlertInGdpr = serializedObject.FindProperty(
                "showTermsAndPrivacyPolicyAlertInGdpr");
            _debugGeography = serializedObject.FindProperty(
                "debugGeography");
            RefreshSynchronizationStatus();
        }

        private void OnDisable()
        {
            MaxAdvertisingConsentBuildSynchronizer.Synchronized -=
                HandleSynchronizationCompleted;
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            EditorGUI.BeginChangeCheck();
            using (new EditorGUI.DisabledScope(
                       EditorApplication.isPlayingOrWillChangePlaymode))
            {
                DrawPropertiesExcluding(
                    serializedObject,
                    "m_Script",
                    "privacyPolicyUrl",
                    "termsOfServiceUrl",
                    "showTermsAndPrivacyPolicyAlertInGdpr",
                    "debugGeography");

                EditorGUILayout.Space();
                EditorUiLayout.DrawSectionHeader("Advertising Consent");
                EditorGUILayout.HelpBox(
                    "This provider asset is the source of truth. Unity " +
                    "Architect mirrors these values to MAX ProjectSettings " +
                    "when they change and immediately before a build.",
                    MessageType.Info);
                EditorGUILayout.PropertyField(
                    _privacyPolicyUrl,
                    new GUIContent("Privacy Policy URL"));
                EditorGUILayout.PropertyField(
                    _termsOfServiceUrl,
                    new GUIContent("Terms of Service URL"));
                EditorGUILayout.PropertyField(
                    _showTermsAlertInGdpr,
                    new GUIContent("Show Terms Alert In GDPR"));
                EditorGUILayout.PropertyField(
                    _debugGeography,
                    new GUIContent("Debug Geography"));
            }

            if (EditorGUI.EndChangeCheck())
            {
                serializedObject.ApplyModifiedProperties();
                RepairSynchronization();
            }

            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorGUILayout.HelpBox(
                    "Advertising provider assets cannot be changed while " +
                    "entering or running Play Mode.",
                    MessageType.Warning);
            }

            DrawStatus();
            EditorGUILayout.Space();
            EditorUiLayout.DrawSectionHeader("Provider Resources");

            if (EditorUiLayout.CompactButton(
                    "Open MAX Consent Setup Guide",
                    184f))
            {
                Application.OpenURL(SetupGuideUrl);
            }
        }

        private void DrawStatus()
        {
            EditorGUILayout.HelpBox(
                (_sdkSettingsSynchronized
                    ? "SDK Sync: Synchronized\n"
                    : "SDK Sync: Out of sync\n") +
                _synchronizationMessage,
                _sdkSettingsSynchronized
                    ? MessageType.Info
                    : MessageType.Error);

            if (!_sdkSettingsSynchronized)
            {
                using (new EditorGUI.DisabledScope(
                           EditorApplication.isPlayingOrWillChangePlaymode))
                {
                    if (EditorUiLayout.PrimaryButton(
                            "Repair SDK Consent Settings"))
                    {
                        RepairSynchronization();
                    }
                }
            }
            else if (!_isSelectedConsentProvider)
            {
                EditorGUILayout.HelpBox(
                    "Settings on this asset are preserved. They become " +
                    "active only when this asset is selected as the " +
                    "Primary Consent Provider.",
                    MessageType.None);
            }
        }

        private void RepairSynchronization()
        {
            try
            {
                MaxAdvertisingConsentBuildSynchronizer.Synchronize();
                RefreshSynchronizationStatus();
            }
            catch (System.Exception exception)
            {
                _sdkSettingsSynchronized = false;
                _synchronizationMessage = exception.Message;
            }

            Repaint();
        }

        private void RefreshSynchronizationStatus()
        {
            try
            {
                _sdkSettingsSynchronized =
                    MaxAdvertisingConsentBuildSynchronizer
                        .TryGetSynchronizationStatus(
                            (MaxAdvertisingProviderFactoryAsset)target,
                            out _isSelectedConsentProvider,
                            out _synchronizationMessage);
            }
            catch (System.Exception exception)
            {
                _sdkSettingsSynchronized = false;
                _isSelectedConsentProvider = false;
                _synchronizationMessage = exception.Message;
            }
        }

        private void HandleSynchronizationCompleted()
        {
            RefreshSynchronizationStatus();
            Repaint();
        }
    }
}
