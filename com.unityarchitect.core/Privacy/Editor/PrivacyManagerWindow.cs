using System;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;

namespace UnityArchitect.Platforms.Unity.Privacy.Editor
{
    public sealed partial class PrivacyManagerWindow : EditorWindow
    {
        [SerializeField]
        private PrivacyConfiguration _configuration;
        [SerializeField]
        private bool _selectionInitialized;
        private PrivacyConsentCatalog _catalog;
        private UnityPrivacyConsentProviderFactoryAsset _provider;
        private UnityPrivacyConsentProviderFactoryAsset _settingsProvider;
        private int _providerTypeIndex;
        private Vector2 _scroll;
        private UnityEditor.Editor _providerEditor;
        private bool _showAdvanced;
        private PrivacyManagerEditorUtility.ProviderOption[]
            _providerOptions =
                Array.Empty<PrivacyManagerEditorUtility.ProviderOption>();
        private string[] _providerOptionNames = Array.Empty<string>();
        private UnityPrivacyConsentProviderFactoryAsset[] _existingProviders =
            Array.Empty<UnityPrivacyConsentProviderFactoryAsset>();

        [MenuItem("Tools/Unity Architect/Privacy/Manager")]
        public static void Open()
        {
            PrivacyManagerWindow window =
                GetWindow<PrivacyManagerWindow>("Privacy Manager");
            window.minSize = EditorUiMetrics.DefaultManagerMinSize;
            window.Show();
            window.Focus();
        }

        private void OnEnable()
        {
            minSize = EditorUiMetrics.DefaultManagerMinSize;
            EditorApplication.projectChanged += HandleProjectChanged;
            Undo.undoRedoPerformed += HandleProjectChanged;
            if (!_selectionInitialized)
            {
                _selectionInitialized = true;
                if (_configuration == null)
                {
                    _configuration = PrivacyManagerEditorUtility.FindFirstAsset<PrivacyConfiguration>();
                }
            }
            SyncSelectedAssets();
            RefreshProviderDiscovery();
        }

        private void OnDisable()
        {
            EditorApplication.projectChanged -= HandleProjectChanged;
            Undo.undoRedoPerformed -= HandleProjectChanged;

            if (_providerEditor != null)
            {
                DestroyImmediate(_providerEditor);
                _providerEditor = null;
            }
        }

        private void OnGUI()
        {
            using (EditorUiPage.Page())
            {
                DrawWindow();
            }
        }

        private void DrawWindow()
        {
            EditorUiLayout.DrawPageHeader(
                "Privacy Manager",
                "Privacy owns consent purposes and the one primary CMP. " +
                "Advertising, Analytics, and other systems consume the " +
                "result after Privacy initializes; they do not duplicate " +
                "this configuration.");

            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            DrawConfiguration();

            if (_configuration == null)
            {
                EditorGUILayout.EndScrollView();
                return;
            }

            DrawCatalog();
            EditorGUILayout.Space(EditorUiMetrics.SectionSpacing);
            DrawProvider();
            EditorGUILayout.Space(EditorUiMetrics.SectionSpacing);
            DrawCompositionStatus();
            EditorGUILayout.Space(EditorUiMetrics.SectionSpacing);
            DrawValidation();
            EditorGUILayout.EndScrollView();
        }

        private void DrawConfiguration()
        {
            using (EditorUiPage.Card("Configuration"))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUI.BeginChangeCheck();
                    _configuration =
                        (PrivacyConfiguration)EditorGUILayout.ObjectField(
                            "Configuration Asset",
                            _configuration,
                            typeof(PrivacyConfiguration),
                            false);

                    if (EditorGUI.EndChangeCheck())
                    {
                        SyncSelectedAssets();
                        ResetProviderEditor();
                    }

                    using (new EditorGUI.DisabledScope(_configuration == null))
                    {
                        if (EditorUiLayout.CompactButton("Select"))
                        {
                            Selection.activeObject = _configuration;
                            EditorGUIUtility.PingObject(_configuration);
                        }
                    }
                }

                using (new EditorGUI.DisabledScope(
                           EditorApplication.isPlayingOrWillChangePlaymode ||
                           _configuration != null))
                {
                    if (EditorUiLayout.PrimaryButton("Create Privacy Configuration"))
                    {
                        CreateConfiguration();
                    }
                }

                if (_configuration == null)
                {
                    EditorGUILayout.HelpBox(
                        "Create or select the one Privacy Configuration " +
                        "referenced by project composition.",
                        MessageType.Warning);
                    return;
                }

                using var serialized = new SerializedObject(_configuration);
                serialized.Update();
                SerializedProperty enabled = serialized.FindProperty("consentFlowEnabled");

                using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
                {
                    EditorGUI.BeginChangeCheck();
                    EditorGUILayout.PropertyField(enabled, new GUIContent("Consent Flow Enabled"));

                    if (EditorGUI.EndChangeCheck())
                    {
                        serialized.ApplyModifiedProperties();
                        PrivacyManagerEditorUtility
                            .InvalidateProjectStateCache();
                        PrivacyPrimaryCmpEditorCoordinator.Synchronize();
                    }
                }

                EditorGUILayout.HelpBox(
                    _configuration.ConsentFlowEnabled
                        ? "Consent is resolved by the selected Primary CMP " +
                          "before Advertising initializes."
                        : "Consent UI is disabled. SDK consent flows are " +
                          "disabled and Privacy resolves purposes as NotRequired; " +
                          "Advertising can still initialize.",
                    _configuration.ConsentFlowEnabled
                        ? MessageType.Info
                        : MessageType.Warning);
                DrawTrackingPermission(serialized);
            }
        }

        private static void DrawTrackingPermission(SerializedObject serialized)
        {
            SerializedProperty asks = serialized.FindProperty("askTrackingPermission");
            SerializedProperty description = serialized.FindProperty("trackingUsageDescription");
            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
            {
                EditorGUILayout.PropertyField(asks);
                if (asks.boolValue)
                {
                    EditorGUILayout.PropertyField(description);
                    EditorGUILayout.PropertyField(serialized.FindProperty("trackingPermissionTimeoutSeconds"));
                }

                serialized.ApplyModifiedProperties();
            }

            if (asks.boolValue && string.IsNullOrWhiteSpace(description.stringValue))
            {
                EditorGUILayout.HelpBox("Write why the app asks; an iOS build stops without it.", MessageType.Error);
            }
        }

        private void DrawCatalog()
        {
            using (EditorUiPage.Card("Consent Catalog"))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUI.BeginChangeCheck();
                    PrivacyConsentCatalog selected =
                        (PrivacyConsentCatalog)EditorGUILayout.ObjectField(
                            "Catalog",
                            _catalog,
                            typeof(PrivacyConsentCatalog),
                            false);

                    if (EditorGUI.EndChangeCheck())
                    {
                        AssignConfigurationReference("catalog", selected, "Select Privacy Consent Catalog");
                    }

                    using (new EditorGUI.DisabledScope(_catalog == null))
                    {
                        if (EditorUiLayout.CompactButton("Select"))
                        {
                            Selection.activeObject = _catalog;
                            EditorGUIUtility.PingObject(_catalog);
                        }
                    }
                }

                using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode || _catalog != null))
                {
                    if (EditorUiLayout.PrimaryButton("Create Consent Catalog"))
                    {
                        CreateCatalog();
                    }
                }

                if (_catalog == null)
                {
                    EditorGUILayout.HelpBox(
                        "Create a catalog with the default " +
                        $"'{PrivacyManagerEditorUtility.DefaultAdsPurposeId}' " +
                        "purpose, or select an existing catalog.",
                        MessageType.Warning);
                    return;
                }

                EditorGUILayout.LabelField("Ads consent purpose", PrivacyManagerEditorUtility.DefaultAdsPurposeId);
                _showAdvanced = EditorGUILayout.Foldout(_showAdvanced, "Advanced Purposes", true);

                if (_showAdvanced)
                {
                    using (SerializedObject serialized =
                           new SerializedObject(_catalog))
                    {
                        serialized.Update();

                        using (new EditorGUI.DisabledScope(
                                   EditorUiProperty.IsAuthoringBusy()))
                        {
                            EditorGUILayout.PropertyField(
                                serialized.FindProperty("purposes"),
                                new GUIContent("Purposes"),
                                true);
                        }

                        serialized.ApplyModifiedProperties();
                    }
                }
            }
        }

        private void DrawValidation()
        {
            using (EditorUiPage.Card("Validation"))
            {
                string[] errors =
                    PrivacyManagerEditorUtility.ValidateConfiguration(_configuration);
                string[] coordinatorErrors =
                    PrivacyPrimaryCmpEditorCoordinator.Validate();

                if (coordinatorErrors.Length > 0)
                {
                    var combined = new string[
                        errors.Length + coordinatorErrors.Length];
                    Array.Copy(errors, combined, errors.Length);
                    Array.Copy(coordinatorErrors, 0, combined, errors.Length, coordinatorErrors.Length);
                    errors = combined;
                }

                if (errors.Length == 0)
                {
                    EditorUiPage.Hint(
                        "Catalog ownership and provider interaction mode are " +
                        "valid.");
                }
                else
                {
                    EditorGUILayout.HelpBox(string.Join("\n", errors), MessageType.Error);
                }

                using (new EditorGUILayout.HorizontalScope())
                {
                    if (EditorUiLayout.CompactButton(
                            "Refresh",
                            EditorUiMetrics.StandardActionWidth,
                            "Refresh Privacy provider and project state."))
                    {
                        PrivacyManagerEditorUtility
                            .InvalidateProjectStateCache();
                        RefreshProviderDiscovery();
                        PrivacyPrimaryCmpEditorCoordinator.Synchronize();
                        ResetProviderEditor();
                        Repaint();
                    }

                    if (EditorUiLayout.CompactButton(
                            "Packages",
                            EditorUiMetrics.StandardActionWidth,
                            "Open Unity Architect Package Setup."))
                    {
                        EditorApplication.ExecuteMenuItem("Tools/Unity Architect/Package Setup");
                    }
                }
            }
        }
    }
}
