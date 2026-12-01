using System;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;

namespace UnityArchitect.Platforms.Unity.Privacy.Editor
{
    public sealed class PrivacyManagerWindow : EditorWindow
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
            EditorGUILayout.Space(EditorUiMetrics.OuterPadding);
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
            EditorUiLayout.DrawSectionHeader("Configuration");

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

                using (new EditorGUI.DisabledScope(
                           _configuration == null))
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
                if (EditorUiLayout.PrimaryButton(
                        "Create Privacy Configuration"))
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
            SerializedProperty enabled = serialized.FindProperty(
                "consentFlowEnabled");

            using (new EditorGUI.DisabledScope(
                       EditorApplication.isPlayingOrWillChangePlaymode))
            {
                EditorGUI.BeginChangeCheck();
                EditorGUILayout.PropertyField(
                    enabled,
                    new GUIContent("Consent Flow Enabled"));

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
        }

        private void DrawCatalog()
        {
            EditorUiLayout.DrawSectionHeader("Consent Catalog");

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
                    AssignConfigurationReference(
                        "catalog",
                        selected,
                        "Select Privacy Consent Catalog");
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

            using (new EditorGUI.DisabledScope(
                       EditorApplication.isPlayingOrWillChangePlaymode ||
                       _catalog != null))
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

            EditorGUILayout.LabelField(
                "Ads consent purpose",
                PrivacyManagerEditorUtility.DefaultAdsPurposeId);
            _showAdvanced = EditorGUILayout.Foldout(
                _showAdvanced,
                "Advanced Purposes",
                true);

            if (_showAdvanced)
            {
                using (SerializedObject serialized =
                       new SerializedObject(_catalog))
                {
                    serialized.Update();

                    using (new EditorGUI.DisabledScope(
                               EditorApplication.isPlayingOrWillChangePlaymode ||
                               EditorApplication.isCompiling ||
                               EditorApplication.isUpdating))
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

        private void DrawProvider()
        {
            EditorUiLayout.DrawSectionHeader("Primary CMP");

            UnityPrivacyConsentProviderFactoryAsset[] activeProviders =
                PrivacyPrimaryCmpEditorCoordinator.GetActiveProviders();
            UnityPrivacyConsentProviderFactoryAsset activeProvider =
                activeProviders.Length == 1 ? activeProviders[0] : null;

            EditorGUILayout.HelpBox(
                !_configuration.ConsentFlowEnabled
                    ? _provider == null
                        ? "Consent Flow is disabled. No Primary CMP will " +
                          "be initialized."
                        : $"Consent Flow is disabled. '{_provider.name}' " +
                          "is preserved but inactive."
                    : activeProviders.Length == 1
                    ? $"Active Primary CMP: {activeProvider.name}. The " +
                      "Privacy Configuration is the source of truth."
                    : activeProviders.Length == 0
                        ? "No provider asset is referenced by a project " +
                          "scene. Assign exactly one provider in project " +
                          "composition."
                        : "Multiple provider assets are referenced by " +
                          "project scenes. Keep exactly one Primary CMP.",
                !_configuration.ConsentFlowEnabled ||
                activeProviders.Length == 1
                    ? MessageType.Info
                    : MessageType.Error);

            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUI.BeginChangeCheck();
                UnityPrivacyConsentProviderFactoryAsset selected =
                    (UnityPrivacyConsentProviderFactoryAsset)
                    EditorGUILayout.ObjectField(
                        "Provider Asset",
                        _provider,
                        typeof(UnityPrivacyConsentProviderFactoryAsset),
                        false);

                if (EditorGUI.EndChangeCheck())
                {
                    AssignConfigurationReference(
                        "providerFactory",
                        selected,
                        "Select Privacy Provider");
                    ResetProviderEditor();
                }

                using (new EditorGUI.DisabledScope(_provider == null))
                {
                    if (EditorUiLayout.CompactButton("Select"))
                    {
                        Selection.activeObject = _provider;
                        EditorGUIUtility.PingObject(_provider);
                    }
                }
            }

            if (_providerOptions.Length == 0)
            {
                EditorGUILayout.HelpBox(
                    "No concrete Privacy provider is available. Install a " +
                    "provider package and its required SDK first.",
                    MessageType.Error);

                if (EditorUiLayout.PrimaryButton("Open Package Setup"))
                {
                    EditorApplication.ExecuteMenuItem(
                        "Tools/Unity Architect/Package Setup");
                }

                return;
            }

            _providerTypeIndex = Mathf.Clamp(
                _providerTypeIndex,
                0,
                _providerOptions.Length - 1);

            using (new EditorGUI.DisabledScope(
                       EditorApplication.isPlayingOrWillChangePlaymode))
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUI.BeginChangeCheck();
                _providerTypeIndex = EditorGUILayout.Popup(
                    "Available Type",
                    _providerTypeIndex,
                    _providerOptionNames);

                if (EditorGUI.EndChangeCheck())
                {
                    RefreshExistingProviderForSelectedType();
                }

                if (_existingProviders.Length > 0)
                {
                    if (EditorUiLayout.CompactButton(
                            "Use",
                            EditorUiMetrics.StandardActionWidth,
                            "Choose an existing provider asset by name and path."))
                    {
                        ShowProviderMenu();
                    }
                }
                else if (EditorUiLayout.CompactButton(
                             "Create",
                             EditorUiMetrics.StandardActionWidth,
                             "Create a provider of the selected type."))
                {
                    CreateProvider(_providerOptions[_providerTypeIndex]);
                }
            }

            if (_provider == null)
            {
                EditorGUILayout.HelpBox(
                    "Create or select the one provider allowed to present " +
                    "consent UI. Use a Composite provider only when passive " +
                    "providers also own other purposes.",
                    MessageType.Warning);
                return;
            }

            EditorGUILayout.Space(4f);
            EditorUiLayout.DrawSectionHeader(
                _settingsProvider == null
                    ? "Provider Settings"
                    : $"Primary CMP Settings — {_settingsProvider.name}");
            UnityEditor.Editor.CreateCachedEditor(
                _settingsProvider ?? _provider,
                null,
                ref _providerEditor);
            if (_providerEditor is PrivacyProviderEditor providerEditor)
            {
                providerEditor.Configuration = _configuration;
            }

            _providerEditor?.OnInspectorGUI();
        }

        private void DrawCompositionStatus()
        {
            EditorUiLayout.DrawSectionHeader("Project Composition");

            string[] configurationScenes =
                PrivacyManagerEditorUtility.GetReferencingScenes(
                    _configuration);
            bool active = configurationScenes.Length > 0;

            EditorGUILayout.HelpBox(
                active
                    ? "The Privacy Configuration is referenced by project " +
                      "composition and is the source of truth."
                    : "The Privacy Configuration is not referenced by a " +
                      "project scene. Assign it to the Privacy Consent " +
                      "installer and register: new UnityPrivacyModule" +
                      "(configuration).",
                active ? MessageType.Info : MessageType.Warning);
        }

        private void DrawValidation()
        {
            EditorUiLayout.DrawSectionHeader("Validation");
            string[] errors =
                PrivacyManagerEditorUtility.ValidateConfiguration(
                    _configuration);
            string[] coordinatorErrors =
                PrivacyPrimaryCmpEditorCoordinator.Validate();

            if (coordinatorErrors.Length > 0)
            {
                var combined = new string[
                    errors.Length + coordinatorErrors.Length];
                Array.Copy(errors, combined, errors.Length);
                Array.Copy(
                    coordinatorErrors,
                    0,
                    combined,
                    errors.Length,
                    coordinatorErrors.Length);
                errors = combined;
            }

            if (errors.Length == 0)
            {
                EditorGUILayout.HelpBox(
                    "Catalog ownership and provider interaction mode are " +
                    "valid.",
                    MessageType.Info);
            }
            else
            {
                EditorGUILayout.HelpBox(
                    string.Join("\n", errors),
                    MessageType.Error);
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
                    EditorApplication.ExecuteMenuItem(
                        "Tools/Unity Architect/Package Setup");
                }
            }
        }

        private void CreateCatalog()
        {
            string path = EditorUtility.SaveFilePanelInProject(
                "Create Privacy Consent Catalog",
                "PrivacyConsentCatalog",
                "asset",
                "Choose where to save the Privacy Consent Catalog.");

            if (string.IsNullOrWhiteSpace(path))
            {
                return;
            }

            _catalog = CreateInstance<PrivacyConsentCatalog>();
            PrivacyManagerEditorUtility.InitializeCatalog(_catalog);
            AssetDatabase.CreateAsset(_catalog, path);
            Undo.RegisterCreatedObjectUndo(
                _catalog,
                "Create Privacy Consent Catalog");
            AssetDatabase.SaveAssets();
            AssignConfigurationReference(
                "catalog",
                _catalog,
                "Assign Privacy Consent Catalog");
            Selection.activeObject = _catalog;
        }

        private void CreateProvider(
            PrivacyManagerEditorUtility.ProviderOption option)
        {
            string path = EditorUtility.SaveFilePanelInProject(
                $"Create {option.DisplayName} Privacy Provider",
                option.Type.Name.Replace("FactoryAsset", string.Empty),
                "asset",
                $"Choose where to save the {option.DisplayName} provider.");

            if (string.IsNullOrWhiteSpace(path))
            {
                return;
            }

            var provider = CreateInstance(option.Type) as
                UnityPrivacyConsentProviderFactoryAsset;

            if (provider == null)
            {
                EditorUtility.DisplayDialog(
                    "Create Privacy Provider",
                    $"Type '{option.Type.FullName}' is not a valid Privacy provider.",
                    "OK");
                return;
            }

            AssetDatabase.CreateAsset(provider, path);
            Undo.RegisterCreatedObjectUndo(
                provider,
                "Create Privacy Provider");
            AssetDatabase.SaveAssets();
            _provider = provider;
            AssignConfigurationReference(
                "providerFactory",
                provider,
                "Assign Privacy Provider");
            RefreshExistingProviderForSelectedType();
            ResetProviderEditor();
            Selection.activeObject = provider;
        }

        private void HandleProjectChanged()
        {
            SyncSelectedAssets();
            RefreshProviderDiscovery();
            Repaint();
        }

        private void RefreshProviderDiscovery()
        {
            _providerOptions =
                PrivacyManagerEditorUtility.GetProviderOptions();
            _providerOptionNames = new string[_providerOptions.Length];

            for (int index = 0; index < _providerOptions.Length; index++)
            {
                _providerOptionNames[index] =
                    _providerOptions[index].DisplayName;
            }

            _providerTypeIndex = _providerOptions.Length == 0
                ? 0
                : Mathf.Clamp(
                    _providerTypeIndex,
                    0,
                    _providerOptions.Length - 1);
            RefreshExistingProviderForSelectedType();
        }

        private void RefreshExistingProviderForSelectedType()
        {
            _existingProviders = _providerOptions.Length == 0
                ? Array.Empty<UnityPrivacyConsentProviderFactoryAsset>()
                : PrivacyManagerEditorUtility.FindProviderAssets(_providerOptions[_providerTypeIndex].Type);
        }

        private void ShowProviderMenu()
        {
            PrivacyConfiguration owner = _configuration;
            Type providerType = _providerOptions[_providerTypeIndex].Type;
            EditorUiSelectionSnapshot snapshot = new EditorUiSelectionSnapshot(owner);
            GenericMenu menu = new GenericMenu();
            foreach (UnityPrivacyConsentProviderFactoryAsset provider in _existingProviders)
            {
                string path = AssetDatabase.GetAssetPath(provider);
                menu.AddItem(new GUIContent(provider.name + " — " + path.Replace('/', '∕')),
                    owner != null && owner.ProviderFactory == provider,
                    () => TryAssignProvider(owner, providerType, provider, snapshot));
            }
            menu.ShowAsContext();
        }

        private bool TryAssignProvider(
            PrivacyConfiguration owner,
            Type providerType,
            UnityPrivacyConsentProviderFactoryAsset provider,
            EditorUiSelectionSnapshot snapshot)
        {
            if (this == null || owner == null || owner != _configuration ||
                !snapshot.IsCurrent() || provider == null ||
                _providerOptions.Length == 0 || _providerTypeIndex >= _providerOptions.Length ||
                _providerOptions[_providerTypeIndex].Type != providerType ||
                Array.IndexOf(PrivacyManagerEditorUtility.FindProviderAssets(providerType), provider) < 0)
            {
                return false;
            }
            AssignConfigurationReference("providerFactory", provider, "Select Privacy Provider");
            ResetProviderEditor();
            Selection.activeObject = provider;
            return true;
        }

        private void ResetProviderEditor()
        {
            if (_providerEditor == null)
            {
                return;
            }

            DestroyImmediate(_providerEditor);
            _providerEditor = null;
        }

        private void CreateConfiguration()
        {
            string path = EditorUtility.SaveFilePanelInProject(
                "Create Privacy Configuration",
                "PrivacyConfiguration",
                "asset",
                "Choose where to save the Privacy Configuration.");

            if (string.IsNullOrWhiteSpace(path))
            {
                return;
            }

            _configuration = CreateInstance<PrivacyConfiguration>();
            AssetDatabase.CreateAsset(_configuration, path);
            Undo.RegisterCreatedObjectUndo(
                _configuration,
                "Create Privacy Configuration");
            AssetDatabase.SaveAssets();
            SyncSelectedAssets();
            Selection.activeObject = _configuration;
        }

        private void AssignConfigurationReference(
            string propertyName,
            UnityEngine.Object value,
            string undoName)
        {
            if (_configuration == null || EditorApplication.isPlayingOrWillChangePlaymode ||
                EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                return;
            }

            using var serialized = new SerializedObject(_configuration);
            Undo.RegisterCompleteObjectUndo(_configuration, undoName);
            serialized.Update();
            SerializedProperty property =
                serialized.FindProperty(propertyName)
                ?? throw new InvalidOperationException(
                    $"PrivacyConfiguration field '{propertyName}' was not found.");
            property.objectReferenceValue = value;
            serialized.ApplyModifiedProperties();
            EditorUtility.SetDirty(_configuration);
            AssetDatabase.SaveAssets();
            PrivacyManagerEditorUtility.InvalidateProjectStateCache();
            SyncSelectedAssets();
            PrivacyPrimaryCmpEditorCoordinator.Synchronize();
        }

        private void SyncSelectedAssets()
        {
            _catalog = _configuration == null
                ? null
                : _configuration.Catalog;
            _provider = _configuration == null
                ? null
                : _configuration.ProviderFactory;
            UnityPrivacyConsentProviderFactoryAsset[] interactive =
                PrivacyManagerEditorUtility
                    .GetConfiguredInteractiveProviders(_configuration);
            _settingsProvider = interactive.Length == 1
                ? interactive[0]
                : _provider;
        }

        private static bool SharesScene(
            string[] catalogScenes,
            string[] providerScenes)
        {
            for (int catalogIndex = 0;
                 catalogIndex < catalogScenes.Length;
                 catalogIndex++)
            {
                for (int providerIndex = 0;
                     providerIndex < providerScenes.Length;
                     providerIndex++)
                {
                    if (string.Equals(
                            catalogScenes[catalogIndex],
                            providerScenes[providerIndex],
                            StringComparison.Ordinal))
                    {
                        return true;
                    }
                }
            }

            return false;
        }
    }
}
