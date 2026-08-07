using AppLovinMax.Scripts.IntegrationManager.Editor;
using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Privacy.AppLovinMAX.Editor
{
    [CustomEditor(
        typeof(AppLovinMaxPrivacyConsentProviderFactoryAsset))]
    public sealed class
        AppLovinMaxPrivacyConsentProviderFactoryAssetEditor :
        UnityEditor.Editor
    {
        private const string SetupGuideUrl =
            "https://support.applovin.com/en/max/unity/overview/" +
            "terms-and-privacy-policy-flow";

        private SerializedProperty _purposeId;
        private AppLovinInternalSettings _settings;
        private bool _consentFlowEnabled;
        private string _privacyPolicyUrl;
        private string _termsOfServiceUrl;
        private bool _showTermsAlertInGdpr;
        private MaxSdkBase.ConsentFlowUserGeography _debugGeography;

        private void OnEnable()
        {
            _purposeId = serializedObject.FindProperty("purposeId");
            _settings = AppLovinInternalSettings.Instance;
            ReloadSettings();
            Undo.undoRedoPerformed += HandleUndoRedo;
        }

        private void OnDisable()
        {
            Undo.undoRedoPerformed -= HandleUndoRedo;
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            using (new EditorGUI.DisabledScope(
                       EditorApplication.isPlayingOrWillChangePlaymode))
            {
                EditorGUILayout.PropertyField(
                    _purposeId,
                    new GUIContent("Consent Purpose"));
                serializedObject.ApplyModifiedProperties();

                EditorGUILayout.Space();
                EditorGUILayout.LabelField(
                    "AppLovin MAX GDPR Consent Flow",
                    EditorStyles.boldLabel);

                EditorGUILayout.HelpBox(
                    "MAX includes Google UMP for GDPR when this flow is " +
                    "enabled and a GDPR Message has been published in " +
                    "AdMob. These fields edit MAX ProjectSettings " +
                    "directly; they are not copied into this provider asset.",
                    MessageType.Info);

                _consentFlowEnabled = EditorGUILayout.Toggle(
                    "Enable Consent Flow",
                    _consentFlowEnabled);

                using (new EditorGUI.DisabledScope(!_consentFlowEnabled))
                {
                    _privacyPolicyUrl = EditorGUILayout.TextField(
                        "Privacy Policy URL",
                        _privacyPolicyUrl ?? string.Empty);
                    _termsOfServiceUrl = EditorGUILayout.TextField(
                        "Terms of Service URL",
                        _termsOfServiceUrl ?? string.Empty);
                    _showTermsAlertInGdpr = EditorGUILayout.Toggle(
                        "Show Terms Alert In GDPR",
                        _showTermsAlertInGdpr);
                    _debugGeography =
                        (MaxSdkBase.ConsentFlowUserGeography)
                        EditorGUILayout.EnumPopup(
                            "Debug Geography",
                            _debugGeography);
                }

                DrawValidation();

                if (GUILayout.Button("Apply MAX Privacy Settings"))
                {
                    ApplySettings();
                }
            }

            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorGUILayout.HelpBox(
                    "MAX Privacy ProjectSettings cannot be changed while " +
                    "entering or running Play Mode.",
                    MessageType.Warning);
            }

            EditorGUILayout.Space();

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Open MAX Integration Manager"))
                {
                    AppLovinIntegrationManagerWindow.ShowManager();
                }

                if (GUILayout.Button("Open GDPR Setup Guide"))
                {
                    Application.OpenURL(SetupGuideUrl);
                }
            }

            EditorGUILayout.HelpBox(
                "Unity cannot create or publish the GDPR Message in the " +
                "AdMob dashboard. Configure the app, languages, consent " +
                "options, and every mediated ad partner there before a " +
                "device test. Use the MAX Integration Manager for iOS " +
                "tracking-description localization.",
                MessageType.None);
        }

        private void DrawValidation()
        {
            bool valid = AppLovinMaxPrivacySettingsValidation.TryValidate(
                _consentFlowEnabled,
                _privacyPolicyUrl,
                _termsOfServiceUrl,
                out string error);

            EditorGUILayout.HelpBox(
                valid
                    ? "MAX GDPR consent settings are ready to save."
                    : error,
                valid ? MessageType.Info : MessageType.Error);
        }

        private void ApplySettings()
        {
            if (!AppLovinMaxPrivacySettingsValidation.TryValidate(
                    _consentFlowEnabled,
                    _privacyPolicyUrl,
                    _termsOfServiceUrl,
                    out string error))
            {
                EditorUtility.DisplayDialog(
                    "MAX Privacy Validation",
                    error,
                    "OK");
                return;
            }

            Undo.RegisterCompleteObjectUndo(
                _settings,
                "Apply MAX Privacy Settings");

            _settings.ConsentFlowEnabled = _consentFlowEnabled;

            if (_consentFlowEnabled)
            {
                _settings.ConsentFlowPrivacyPolicyUrl =
                    _privacyPolicyUrl.Trim();
                _settings.ConsentFlowTermsOfServiceUrl =
                    string.IsNullOrWhiteSpace(_termsOfServiceUrl)
                        ? string.Empty
                        : _termsOfServiceUrl.Trim();
                _settings.ShouldShowTermsAndPrivacyPolicyAlertInGDPR =
                    _showTermsAlertInGdpr;
                _settings.DebugUserGeography = _debugGeography;
            }

            _settings.Save();
            ReloadSettings();
        }

        private void HandleUndoRedo()
        {
            if (_settings == null)
            {
                return;
            }

            _settings.Save();
            ReloadSettings();
            Repaint();
        }

        private void ReloadSettings()
        {
            if (_settings == null)
            {
                return;
            }

            _consentFlowEnabled = _settings.ConsentFlowEnabled;
            _privacyPolicyUrl =
                _settings.ConsentFlowPrivacyPolicyUrl ?? string.Empty;
            _termsOfServiceUrl =
                _settings.ConsentFlowTermsOfServiceUrl ?? string.Empty;
            _showTermsAlertInGdpr =
                _settings.ShouldShowTermsAndPrivacyPolicyAlertInGDPR;
            _debugGeography = _settings.DebugUserGeography;
        }
    }
}
