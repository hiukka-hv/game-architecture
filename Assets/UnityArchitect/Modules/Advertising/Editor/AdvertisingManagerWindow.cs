using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Editor.PackageManagement;
using UnityArchitect.Platforms.Unity.EditorUi;

namespace UnityArchitect.Platforms.Unity.Advertising.Editor
{
    public sealed class AdvertisingManagerWindow : EditorWindow
    {
        [SerializeField]
        private AdvertisingConfiguration _configuration;
        [SerializeField]
        private bool _selectionInitialized;
        [SerializeField]
        private AdvertisingCatalog _catalog;
        private UnityAdvertisingProviderFactoryAsset _providerToAdd;
        private int _providerIndex;
        private Vector2 _scroll;
        private List<string> _creationErrors;
        private AdvertisingCatalog _creationHealthCatalog;

        [MenuItem("Tools/Unity Architect/Advertising/Manager")]
        public static void Open()
        {
            Open(null);
        }

        internal static void Open(AdvertisingCatalog catalog)
        {
            AdvertisingManagerWindow window =
                GetWindow<AdvertisingManagerWindow>("Advertising Manager");
            window.minSize = EditorUiMetrics.DefaultManagerMinSize;

            if (catalog != null)
            {
                if (window._configuration != null && window._configuration.Catalog != catalog)
                {
                    window._configuration = null;
                }
                window._selectionInitialized = true;
                window._catalog = catalog;
                window._providerIndex = 0;
            }

            window.Show();
            window.Focus();
            window.Repaint();
        }

        private void OnEnable()
        {
            minSize = EditorUiMetrics.DefaultManagerMinSize;
            EditorApplication.projectChanged += HandleProjectChanged;
            if (!_selectionInitialized)
            {
                _selectionInitialized = true;
                if (_configuration == null)
                {
                    _configuration = FindFirstAsset<AdvertisingConfiguration>();
                }
                _catalog = _configuration != null ? _configuration.Catalog : _catalog;
            }
        }

        private void OnDisable()
        {
            EditorApplication.projectChanged -= HandleProjectChanged;
        }

        private void HandleProjectChanged()
        {
            InvalidateCreationHealth();
            Repaint();
        }

        private void OnGUI()
        {
            EditorGUILayout.Space(EditorUiMetrics.OuterPadding);
            EditorUiLayout.DrawPageHeader(
                "Advertising Manager",
                "Choose a provider, then create only the concrete ad types " +
                "implemented by that provider package.");
            EditorGUILayout.HelpBox(
                "Editor Play Mode automatically presents every configured " +
                "production placement through the visual Simulator. Device " +
                "builds always use the configured MAX, AdMob, or other " +
                "production provider. Do not add a separate Simulation " +
                "provider to a production catalog.",
                MessageType.Info);

            EditorUiLayout.DrawSectionHeader("Configuration");
            EditorGUI.BeginChangeCheck();
            _configuration =
                (AdvertisingConfiguration)EditorGUILayout.ObjectField(
                    "Configuration",
                    _configuration,
                    typeof(AdvertisingConfiguration),
                    false);

            if (EditorGUI.EndChangeCheck())
            {
                _catalog = _configuration?.Catalog;
                _providerIndex = 0;
                InvalidateCreationHealth();
            }

            if (_configuration == null)
            {
                EditorGUILayout.HelpBox(
                    "Create or select an Advertising Configuration. It owns the catalog, Ads consent workflow, Primary Consent Provider, and global access policy.",
                    MessageType.Warning);
                _catalog = (AdvertisingCatalog)EditorGUILayout.ObjectField(
                    "Catalog To Adopt",
                    _catalog,
                    typeof(AdvertisingCatalog),
                    false);
            }
            else
            {
                DrawConfiguration();
                _catalog = _configuration.Catalog;
            }

            DrawCatalogActions();

            if (_catalog == null)
            {
                EditorGUILayout.HelpBox(
                    "Create or select an Advertising Catalog.",
                    MessageType.Warning);
                return;
            }

            if (_catalog.Providers.Count == 0)
            {
                EditorGUILayout.HelpBox(
                    "Add a provider before creating an ad placement.",
                    MessageType.Warning);
                return;
            }

            bool canCreate = DrawCreationHealth();

            UnityAdvertisingProviderFactoryAsset provider =
                DrawProviderSelector();

            if (provider == null)
            {
                EditorGUILayout.HelpBox(
                    "The selected provider reference is missing.",
                    MessageType.Error);
                return;
            }

            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            DrawAdTypes(provider, canCreate);
            EditorGUILayout.Space(8f);
            if (DrawBindings(provider))
            {
                InvalidateCreationHealth();
            }
            EditorGUILayout.Space(8f);
            DrawShowConditions(provider);
            EditorGUILayout.Space(8f);
            DrawValidation();
            EditorGUILayout.EndScrollView();
        }

        private void DrawConfiguration()
        {
            var serialized = new SerializedObject(_configuration);
            serialized.Update();
            SerializedProperty catalog = serialized.FindProperty("catalog");
            SerializedProperty consentEnabled =
                serialized.FindProperty("consentEnabled");
            SerializedProperty primary =
                serialized.FindProperty("primaryConsentProvider");
            SerializedProperty accessPolicy =
                serialized.FindProperty("accessPolicyFactory");

            using (new EditorGUI.DisabledScope(
                       EditorApplication.isPlayingOrWillChangePlaymode))
            {
                EditorGUILayout.PropertyField(
                    catalog,
                    new GUIContent("Catalog"));
                AdvertisingConfigurationEditorGUI.DrawConsentFields(
                    catalog,
                    consentEnabled,
                    primary);

                EditorGUILayout.PropertyField(
                    accessPolicy,
                    new GUIContent(
                        "Access Policy (Optional)",
                        "Optional global advertising gate. When empty, all configured placements remain eligible before their own show conditions are evaluated."));
            }

            if (serialized.ApplyModifiedProperties())
            {
                EditorUtility.SetDirty(_configuration);
                _providerIndex = 0;
                AdvertisingConsentProviderEditorIntegrationRegistry
                    .Invalidate();
            }

            DrawConsentHealth();

            if (_configuration.ConsentEnabled &&
                _configuration.PrimaryConsentProvider != null)
            {
                AdvertisingConsentProviderEditorIntegrationRegistry
                    .DrawStatus(
                        _configuration.PrimaryConsentProvider);
            }
        }

        private void DrawConsentHealth()
        {
            if (!_configuration.ConsentEnabled)
            {
                EditorGUILayout.HelpBox(
                    "Ads consent is disabled. Advertising uses a NotRequired no-op consent service.",
                    MessageType.Info);
                return;
            }

            UnityAdvertisingProviderFactoryAsset primary =
                _configuration.PrimaryConsentProvider;

            if (primary == null)
            {
                EditorGUILayout.HelpBox(
                    "Select one Primary Consent Provider before running on a device.",
                    MessageType.Error);
                return;
            }

            bool registered = false;

            if (_configuration.Catalog != null)
            {
                for (int index = 0;
                     index < _configuration.Catalog.Providers.Count;
                     index++)
                {
                    if (ReferenceEquals(
                            _configuration.Catalog.Providers[index],
                            primary))
                    {
                        registered = true;
                        break;
                    }
                }
            }

            if (!registered || !primary.SupportsAdvertisingConsent)
            {
                EditorGUILayout.HelpBox(
                    !registered
                        ? "Primary Consent Provider must be registered in the selected Advertising Catalog."
                        : $"Provider '{primary.name}' does not implement Advertising consent.",
                    MessageType.Error);
            }
        }

        private void DrawCatalogActions()
        {
            using (new EditorGUI.DisabledScope(
                       EditorApplication.isPlayingOrWillChangePlaymode))
            using (new EditorGUILayout.HorizontalScope())
            {
                if (_configuration == null &&
                    EditorUiLayout.CompactButton(
                        "Config",
                        EditorUiMetrics.StandardActionWidth,
                        "Create an Advertising Configuration asset."))
                {
                    CreateConfiguration();
                }

                if (_catalog == null && EditorUiLayout.CompactButton(
                        "Catalog",
                        EditorUiMetrics.StandardActionWidth,
                        "Create an Advertising Catalog asset."))
                {
                    CreateCatalog();
                }

                using (new EditorGUI.DisabledScope(_catalog == null))
                {
                    if (EditorUiLayout.CompactButton(
                            "Provider",
                            EditorUiMetrics.StandardActionWidth,
                            "Create an Advertising provider asset."))
                    {
                        ShowAddProviderMenu(GUILayoutUtility.GetLastRect());
                    }
                }

                GUILayout.FlexibleSpace();

                if (EditorUiLayout.CompactButton(
                        "SDK Setup",
                        EditorUiMetrics.StandardActionWidth,
                        "Open package and provider SDK setup."))
                {
                    UnityArchitectPackageSetupWindow.Open();
                }
            }

            if (_catalog == null)
            {
                return;
            }

            using (new EditorGUILayout.HorizontalScope(
                       EditorStyles.helpBox))
            {
                _providerToAdd =
                    (UnityAdvertisingProviderFactoryAsset)
                    EditorGUILayout.ObjectField(
                        new GUIContent(
                            "Add Existing Provider",
                            "Drag a provider asset here. Its existing placement bindings are adopted into this catalog in one validated operation."),
                        _providerToAdd,
                        typeof(UnityAdvertisingProviderFactoryAsset),
                        false);

                using (new EditorGUI.DisabledScope(
                           EditorApplication.isPlayingOrWillChangePlaymode ||
                           _providerToAdd == null))
                {
                    if (EditorUiLayout.CompactButton("Add"))
                    {
                        AddExistingProvider();
                    }
                }
            }
        }

        private void AddExistingProvider()
        {
            UnityAdvertisingProviderFactoryAsset provider = _providerToAdd;

            if (!AdvertisingCatalogEditorUtility.TryAdoptExistingProvider(
                    _catalog,
                    provider,
                    out string error))
            {
                EditorUtility.DisplayDialog(
                    "Add Existing Advertising Provider",
                    error,
                    "OK");
                return;
            }

            for (int index = 0; index < _catalog.Providers.Count; index++)
            {
                if (ReferenceEquals(_catalog.Providers[index], provider))
                {
                    _providerIndex = index;
                    break;
                }
            }

            _providerToAdd = null;
            Selection.activeObject = provider;
            Repaint();
        }

        private UnityAdvertisingProviderFactoryAsset DrawProviderSelector()
        {
            int count = _catalog.Providers.Count;
            _providerIndex = Mathf.Clamp(_providerIndex, 0, count - 1);
            var names = new string[count];

            for (int index = 0; index < count; index++)
            {
                UnityAdvertisingProviderFactoryAsset candidate =
                    _catalog.Providers[index];
                AdvertisingProviderAttribute metadata =
                    AdvertisingAdMetadata.GetProvider(candidate?.GetType());
                names[index] = candidate == null
                    ? "Missing Provider"
                    : $"{metadata?.DisplayName ?? candidate.GetType().Name} — {candidate.name}";
            }

            _providerIndex = EditorGUILayout.Popup(
                "Provider",
                _providerIndex,
                names);
            UnityAdvertisingProviderFactoryAsset provider =
                _catalog.Providers[_providerIndex];

            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(true))
                {
                    EditorGUILayout.ObjectField(
                        "Selected Provider",
                        provider,
                        provider == null
                            ? typeof(UnityAdvertisingProviderFactoryAsset)
                            : provider.GetType(),
                        false);
                }

                using (new EditorGUI.DisabledScope(provider == null))
                {
                    if (EditorUiLayout.CompactButton("Select"))
                    {
                        Selection.activeObject = provider;
                    }
                }
            }

            return provider;
        }

        private void DrawAdTypes(
            UnityAdvertisingProviderFactoryAsset provider,
            bool canCreate)
        {
            EditorUiLayout.DrawSectionHeader("Ad Types");
            AdvertisingCatalogEditorUtility.AdTypeOption[] options =
                AdvertisingCatalogEditorUtility.GetAdTypeOptions(provider);

            if (options.Length == 0)
            {
                EditorGUILayout.HelpBox(
                    "This provider package does not contain any valid concrete ad types.",
                    MessageType.Error);
                return;
            }

            for (int index = 0; index < options.Length; index++)
            {
                AdvertisingCatalogEditorUtility.AdTypeOption option =
                    options[index];
                int count =
                    AdvertisingCatalogEditorUtility.CountBindingsOfType(
                        provider,
                        option.Type);

                using (new EditorGUILayout.HorizontalScope(
                           EditorStyles.helpBox))
                {
                    EditorGUILayout.LabelField(
                        new GUIContent(
                            option.Format.DisplayName,
                            option.Type.FullName),
                        GUILayout.MinWidth(120f));
                    GUILayout.Label(
                        count == 1
                            ? "1 placement"
                            : $"{count} placements",
                        EditorStyles.miniLabel,
                        GUILayout.Width(82f));

                    using (new EditorGUI.DisabledScope(
                               EditorApplication.isPlayingOrWillChangePlaymode ||
                               !canCreate))
                    {
                        if (EditorUiLayout.CompactButton(
                                "Create",
                                EditorUiMetrics.CompactActionWidth,
                                "Create a placement of this ad type."))
                        {
                            EditorUiLayout.ShowCenteredPopup(
                                new AdvertisingPlacementCreatePopup(
                                    _catalog,
                                    provider,
                                    option.Type),
                                position.size);
                        }
                    }
                }
            }
        }

        private bool DrawCreationHealth()
        {
            List<string> errors = GetCreationErrors();

            if (errors.Count == 0)
            {
                return true;
            }

            EditorGUILayout.HelpBox(
                "Create is blocked until invalid provider bindings are repaired.\n\n" +
                string.Join("\n", errors),
                MessageType.Error);

            using (new EditorGUI.DisabledScope(
                       EditorApplication.isPlayingOrWillChangePlaymode))
            {
                if (EditorUiLayout.PrimaryButton(
                        "Repair Invalid Bindings"))
                {
                    int removed =
                        AdvertisingCatalogEditorUtility.RepairInvalidBindings(
                            _catalog);
                    EditorUtility.DisplayDialog(
                        "Repair Advertising Bindings",
                        removed > 0
                            ? $"Removed {removed} invalid provider binding(s)."
                            : "No repairable binding was found. Fix missing provider references in the Catalog Inspector.",
                        "OK");
                    InvalidateCreationHealth();
                    Repaint();
                }
            }

            return false;
        }

        private List<string> GetCreationErrors()
        {
            if (_creationErrors == null ||
                _creationHealthCatalog != _catalog)
            {
                _creationErrors = AdvertisingCatalogEditorUtility
                    .GetCreationBlockingErrors(_catalog);
                _creationHealthCatalog = _catalog;
            }

            return _creationErrors;
        }

        private void InvalidateCreationHealth()
        {
            _creationErrors = null;
            _creationHealthCatalog = null;
        }

        private static bool DrawBindings(
            UnityAdvertisingProviderFactoryAsset provider)
        {
            EditorUiLayout.DrawSectionHeader("Provider Bindings");
            var serialized = new SerializedObject(provider);
            serialized.Update();

            using (new EditorGUI.DisabledScope(
                       EditorApplication.isPlayingOrWillChangePlaymode))
            {
                EditorGUILayout.PropertyField(
                    serialized.FindProperty("bindings"),
                    new GUIContent("Placements"),
                    true);
            }

            return serialized.ApplyModifiedProperties();
        }

        private static void DrawShowConditions(
            UnityAdvertisingProviderFactoryAsset provider)
        {
            EditorUiLayout.DrawSectionHeader(
                "Placement Show Conditions",
                "Conditions are reusable assets evaluated only when " +
                "presenting an ad. Select a placement to assign, create, " +
                "remove, or reorder its condition assets.");

            if (provider.Bindings.Count == 0)
            {
                EditorGUILayout.LabelField(
                    "No placements are bound to this provider.",
                    EditorStyles.miniLabel);
                return;
            }

            for (int index = 0; index < provider.Bindings.Count; index++)
            {
                AdvertisingPlacementAsset placement =
                    provider.Bindings[index]?.Placement;

                if (placement == null)
                {
                    continue;
                }

                using (new EditorGUILayout.HorizontalScope(
                           EditorStyles.helpBox))
                {
                    EditorGUILayout.ObjectField(
                        placement,
                        placement.GetType(),
                        false);
                    int count = placement.ShowConditions.Count;
                    GUILayout.Label(
                        count == 1
                            ? "1 condition"
                            : $"{count} conditions",
                        EditorStyles.miniLabel,
                        GUILayout.Width(82f));

                    if (EditorUiLayout.CompactButton("Edit"))
                    {
                        Selection.activeObject = placement;
                        EditorGUIUtility.PingObject(placement);
                    }
                }
            }
        }

        private void DrawValidation()
        {
            EditorUiLayout.DrawSectionHeader("Validation");
            if (!EditorUiLayout.PrimaryButton("Validate Catalog"))
            {
                return;
            }

            AdvertisingCatalogEditorUtility.Invalidate();
            List<string> errors =
                AdvertisingCatalogEditorUtility.ValidateCatalog(_catalog);
            EditorUtility.DisplayDialog(
                "Advertising Catalog Validation",
                errors.Count == 0
                    ? "Providers, concrete ad types, bindings, and platform Ad Unit IDs are valid."
                    : string.Join("\n\n", errors),
                "OK");
        }

        private void ShowAddProviderMenu(Rect anchor)
        {
            AdvertisingCatalogEditorUtility.ProviderTypeOption[] options =
                AdvertisingCatalogEditorUtility.GetProviderTypeOptions();
            var menu = new GenericMenu();

            if (options.Length == 0)
            {
                menu.AddDisabledItem(
                    new GUIContent("No provider packages found"));
            }

            for (int index = 0; index < options.Length; index++)
            {
                AdvertisingCatalogEditorUtility.ProviderTypeOption option =
                    options[index];
                bool exists = ContainsProviderType(option.Type);

                if (exists)
                {
                    menu.AddDisabledItem(
                        new GUIContent($"{option.DisplayName} (Added)"));
                }
                else
                {
                    Type providerType = option.Type;
                    string displayName = option.DisplayName;
                    menu.AddItem(
                        new GUIContent(displayName),
                        false,
                        () => CreateProvider(providerType, displayName));
                }
            }

            menu.DropDown(anchor);
        }

        private bool ContainsProviderType(Type providerType)
        {
            for (int index = 0; index < _catalog.Providers.Count; index++)
            {
                UnityAdvertisingProviderFactoryAsset provider =
                    _catalog.Providers[index];

                if (provider != null && provider.GetType() == providerType)
                {
                    return true;
                }
            }

            return false;
        }

        private void CreateCatalog()
        {
            string path = EditorUtility.SaveFilePanelInProject(
                "Create Advertising Catalog",
                "AdvertisingCatalog",
                "asset",
                "Choose where to save the Advertising Catalog.");

            if (string.IsNullOrEmpty(path))
            {
                return;
            }

            _catalog = CreateInstance<AdvertisingCatalog>();
            AssetDatabase.CreateAsset(_catalog, path);
            Undo.RegisterCreatedObjectUndo(
                _catalog,
                "Create Advertising Catalog");
            AssetDatabase.SaveAssets();
            Selection.activeObject = _catalog;
            _providerIndex = 0;

            if (_configuration != null)
            {
                var serialized = new SerializedObject(_configuration);
                serialized.FindProperty("catalog").objectReferenceValue =
                    _catalog;
                serialized.ApplyModifiedProperties();
                EditorUtility.SetDirty(_configuration);
                AssetDatabase.SaveAssets();
            }
        }

        private void CreateConfiguration()
        {
            string path = EditorUtility.SaveFilePanelInProject(
                "Create Advertising Configuration",
                "AdvertisingConfiguration",
                "asset",
                "Choose where to save the Advertising Configuration.");

            if (string.IsNullOrEmpty(path))
            {
                return;
            }

            _configuration = CreateInstance<AdvertisingConfiguration>();
            AssetDatabase.CreateAsset(_configuration, path);
            Undo.RegisterCreatedObjectUndo(
                _configuration,
                "Create Advertising Configuration");

            if (_catalog != null)
            {
                var serialized = new SerializedObject(_configuration);
                serialized.FindProperty("catalog").objectReferenceValue =
                    _catalog;
                serialized.ApplyModifiedProperties();
            }

            EditorUtility.SetDirty(_configuration);
            AssetDatabase.SaveAssets();
            Selection.activeObject = _configuration;
        }

        private void CreateProvider(Type providerType, string displayName)
        {
            if (_catalog == null ||
                providerType == null ||
                ContainsProviderType(providerType))
            {
                return;
            }

            string path = EditorUtility.SaveFilePanelInProject(
                $"Create {displayName} Provider",
                CreateProviderFileName(displayName),
                "asset",
                $"Choose where to save the {displayName} provider.");

            if (string.IsNullOrEmpty(path))
            {
                return;
            }

            var provider = ScriptableObject.CreateInstance(providerType)
                as UnityAdvertisingProviderFactoryAsset;

            if (provider == null)
            {
                EditorUtility.DisplayDialog(
                    "Create Advertising Provider",
                    $"Type '{providerType.Name}' did not create a Unity advertising provider.",
                    "OK");
                return;
            }

            AssetDatabase.CreateAsset(provider, path);
            Undo.RegisterCreatedObjectUndo(
                provider,
                "Create Advertising Provider");
            AdvertisingPlacementCreatePopup.AddReference(
                _catalog,
                "providers",
                provider);
            AssetDatabase.SaveAssets();
            _providerIndex = _catalog.Providers.Count - 1;
            Selection.activeObject = provider;
        }

        private static string CreateProviderFileName(string displayName)
        {
            string compact = string.IsNullOrWhiteSpace(displayName)
                ? "Advertising"
                : displayName.Replace(" ", string.Empty);
            return $"{compact}AdvertisingProvider";
        }

        private static T FindFirstAsset<T>()
            where T : UnityEngine.Object
        {
            string[] guids = AssetDatabase.FindAssets($"t:{typeof(T).Name}");

            if (guids.Length != 1)
            {
                return null;
            }

            string path = AssetDatabase.GUIDToAssetPath(guids[0]);
            return AssetDatabase.LoadAssetAtPath<T>(path);
        }
    }
}
