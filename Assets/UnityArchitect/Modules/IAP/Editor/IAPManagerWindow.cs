using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;

namespace UnityArchitect.Platforms.Unity.IAP.Editor
{
    public sealed class IAPManagerWindow : EditorWindow
    {
        private const string MenuPath =
            "Tools/Unity Architect/IAP/IAP Manager";
        private const double ProjectChangeDebounceSeconds = 0.25d;
        private const float CompactLayoutThreshold = 520f;
        private static readonly GUIContent[] ManagerTabs =
        {
            new GUIContent("Products", "Author store products."),
            new GUIContent("Fulfillment", "Configure purchase grants."),
            new GUIContent("Verification", "Configure server verification."),
            new GUIContent("Settings", "Configure store timeouts.")
        };
        private static readonly GUIContent[] CompactManagerTabs =
        {
            new GUIContent("Products", "Author store products."),
            new GUIContent("Grant", "Configure purchase fulfillment."),
            new GUIContent("Verify", "Configure server verification."),
            new GUIContent("Settings", "Configure store timeouts.")
        };
        private static readonly GUILayoutOption[] TabOptions =
        {
            GUILayout.Height(EditorUiMetrics.ToolbarHeight)
        };
        private static readonly GUILayoutOption[] ConfigurationLabelOptions =
        {
            GUILayout.Width(116f)
        };
        private static readonly GUILayoutOption[] FooterStatusOptions =
        {
            GUILayout.Height(EditorUiMetrics.ToolbarHeight)
        };
        private static readonly GUILayoutOption[] FooterActionOptions =
        {
            GUILayout.Width(EditorUiMetrics.StandardActionWidth),
            GUILayout.Height(EditorUiMetrics.ToolbarHeight)
        };
        private static readonly GUIContent ConfigurationContent =
            new GUIContent("Configuration");
        private static readonly GUIContent CatalogContent =
            new GUIContent("Catalog");
        private static readonly GUIContent ProcessorFactoryContent =
            new GUIContent("Processor Factory");
        private static readonly GUIContent UseVerificationContent =
            new GUIContent("Use Server Verification");
        private static readonly GUIContent VerificationFactoryContent =
            new GUIContent("Verification Factory");

        private enum ManagerTab
        {
            Products,
            Fulfillment,
            Verification,
            Settings
        }

        private IAPConfiguration[] _configurations =
            Array.Empty<IAPConfiguration>();
        [SerializeField]
        private IAPConfiguration _configuration;
        [SerializeField]
        private bool _selectionInitialized;
        private SerializedObject _serializedConfiguration;
        private readonly IAPProductListGUI _productList =
            new IAPProductListGUI();
        private List<string> _validationMessages = new List<string>();
        private Vector2 _scroll;
        private Vector2 _validationScroll;
        private bool _showProductValidation;
        private ManagerTab _selectedTab;
        private double _refreshDueTime;

        [MenuItem(MenuPath)]
        public static void Open()
        {
            IAPManagerWindow window =
                GetWindow<IAPManagerWindow>("IAP Manager");
            window.minSize = EditorUiMetrics.DefaultManagerMinSize;
        }

        public static void Open(IAPConfiguration configuration)
        {
            IAPManagerWindow window =
                GetWindow<IAPManagerWindow>("IAP Manager");
            window.minSize = EditorUiMetrics.DefaultManagerMinSize;
            window.SelectConfiguration(configuration);
        }

        public static void Open(IAPCatalog catalog)
        {
            IAPManagerWindow window =
                GetWindow<IAPManagerWindow>("IAP Manager");
            window.minSize = EditorUiMetrics.DefaultManagerMinSize;
            window.RefreshNow();
            window.SelectCatalogConfiguration(catalog);
            window._selectedTab = ManagerTab.Products;
            window.Show();
            window.Focus();
        }

        private void OnEnable()
        {
            EditorApplication.projectChanged += OnProjectChanged;
            Undo.undoRedoPerformed += OnUndoRedo;
            RefreshNow();
        }

        private void OnDisable()
        {
            EditorApplication.projectChanged -= OnProjectChanged;
            EditorApplication.update -= RefreshWhenDue;
            Undo.undoRedoPerformed -= OnUndoRedo;
            _serializedConfiguration?.Dispose();
            _serializedConfiguration = null;
            _productList.Dispose();
        }

        private void OnGUI()
        {
            EditorUiLayout.DrawPageHeader(
                "IAP Manager",
                "Configure products, fulfillment and purchase verification.");
            DrawConfigurationBar();

            if (_configuration == null ||
                _serializedConfiguration == null)
            {
                EditorGUILayout.HelpBox(
                    "Create an IAP Configuration to define the Catalog, " +
                    "fulfillment and optional server verification.",
                    MessageType.Info);
                return;
            }

            _selectedTab = (ManagerTab)GUILayout.Toolbar(
                (int)_selectedTab,
                EditorGUIUtility.currentViewWidth < 420f
                    ? CompactManagerTabs
                    : ManagerTabs,
                TabOptions);
            EditorGUILayout.Space(EditorUiMetrics.InnerSpacing);

            bool editorBusy = IsEditorBusy();
            if (editorBusy)
            {
                EditorGUILayout.HelpBox(
                    GetEditingLockMessage(),
                    MessageType.Info);
            }

            bool usePageScroll = _selectedTab != ManagerTab.Products;
            if (usePageScroll)
            {
                _scroll = EditorGUILayout.BeginScrollView(_scroll);
            }
            using (new EditorGUI.DisabledScope(editorBusy))
            {
                DrawConfiguration();
            }
            if (usePageScroll)
            {
                EditorGUILayout.EndScrollView();
            }
            DrawFooter();
        }

        private void DrawConfigurationBar()
        {
            if (EditorGUIUtility.currentViewWidth < CompactLayoutThreshold)
            {
                using (new EditorGUILayout.VerticalScope(
                           EditorStyles.helpBox))
                {
                    DrawConfigurationField(true);
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        GUILayout.FlexibleSpace();
                        DrawConfigurationActions();
                    }
                }

                return;
            }

            using (new EditorGUILayout.HorizontalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField(
                    "IAP Configuration",
                    EditorStyles.boldLabel,
                    ConfigurationLabelOptions);
                DrawConfigurationField(false);
                DrawConfigurationActions();
            }
        }

        private void DrawConfigurationField(bool includeLabel)
        {
            EditorGUI.BeginChangeCheck();
            IAPConfiguration selected = includeLabel
                ? (IAPConfiguration)EditorGUILayout.ObjectField(
                    ConfigurationContent,
                    _configuration,
                    typeof(IAPConfiguration),
                    false)
                : (IAPConfiguration)EditorGUILayout.ObjectField(
                    _configuration,
                    typeof(IAPConfiguration),
                    false);

            if (EditorGUI.EndChangeCheck())
            {
                SelectConfiguration(selected);
            }
        }

        private void DrawConfigurationActions()
        {
            using (EditorUiProperty.AuthoringBusyScope())
            {
                if (EditorUiLayout.CompactButton(
                        "Create",
                        tooltip: "Create an IAP Configuration asset."))
                {
                    CreateConfiguration();
                }
            }

            using (new EditorGUI.DisabledScope(_configuration == null))
            {
                if (EditorUiLayout.CompactButton(
                        "Ping",
                        tooltip: "Reveal the selected configuration."))
                {
                    Selection.activeObject = _configuration;
                    EditorGUIUtility.PingObject(_configuration);
                }
            }

            if (_configurations.Length > 1 &&
                EditorUiLayout.CompactButton(
                    "Next",
                    tooltip: "Select the next IAP Configuration."))
            {
                int index = Array.IndexOf(
                    _configurations,
                    _configuration);
                SelectConfiguration(
                    _configurations[
                        (index + 1) % _configurations.Length]);
            }
        }

        private void DrawConfiguration()
        {
            _serializedConfiguration.Update();

            SerializedProperty catalog =
                _serializedConfiguration.FindProperty("catalog");
            SerializedProperty processor =
                _serializedConfiguration.FindProperty(
                    "purchaseProcessor");
            SerializedProperty useVerification =
                _serializedConfiguration.FindProperty(
                    "useServerToServerVerification");
            SerializedProperty verification =
                _serializedConfiguration.FindProperty(
                    "serverVerification");

            if (_selectedTab != ManagerTab.Products)
            {
                DrawSetupSummary(catalog, processor, useVerification, verification);
            }

            switch (_selectedTab)
            {
                case ManagerTab.Fulfillment:
                    DrawFulfillmentSection(processor);
                    break;
                case ManagerTab.Verification:
                    DrawVerificationSection(
                        useVerification,
                        verification);
                    break;
                case ManagerTab.Settings:
                    DrawSettingsSection();
                    break;
                default:
                    DrawProductsSection(catalog);
                    break;
            }

            if (_serializedConfiguration.ApplyModifiedProperties())
            {
                EditorUtility.SetDirty(_configuration);
                RefreshValidation();
            }

            if (_selectedTab == ManagerTab.Products && _validationMessages.Count > 0)
            {
                _showProductValidation = EditorGUILayout.Foldout(
                    _showProductValidation, "Configuration Issues", true);
                if (_showProductValidation)
                {
                    _validationScroll = EditorGUILayout.BeginScrollView(
                        _validationScroll, GUILayout.MaxHeight(96f));
                    DrawValidationMessages();
                    EditorGUILayout.EndScrollView();
                }
            }
            else
            {
                DrawValidationMessages();
            }
        }

        private static void DrawSetupSummary(
            SerializedProperty catalog,
            SerializedProperty processor,
            SerializedProperty useVerification,
            SerializedProperty verification)
        {
            IAPCatalog catalogAsset =
                catalog.objectReferenceValue as IAPCatalog;
            int productCount = catalogAsset == null
                ? 0
                : catalogAsset.Entries.Count;
            bool verificationReady =
                !useVerification.boolValue ||
                verification.objectReferenceValue != null;

            bool compact =
                EditorGUIUtility.currentViewWidth < CompactLayoutThreshold;
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Label(
                        catalogAsset == null
                            ? "Catalog: Missing"
                            : $"Products: {productCount}",
                        EditorStyles.miniBoldLabel);
                    if (!compact)
                    {
                        GUILayout.FlexibleSpace();
                        GUILayout.Label(
                            processor.objectReferenceValue == null
                                ? "Fulfillment: Missing"
                                : "Fulfillment: Ready",
                            EditorStyles.miniLabel);
                        GUILayout.Space(12f);
                        GUILayout.Label(
                            useVerification.boolValue
                                ? verificationReady
                                    ? "Verification: Ready"
                                    : "Verification: Missing"
                                : "Verification: Off",
                            EditorStyles.miniLabel);
                    }
                }

                if (compact)
                {
                    GUILayout.Label(
                        processor.objectReferenceValue == null
                            ? "Fulfillment: Missing"
                            : "Fulfillment: Ready",
                        EditorStyles.miniLabel);
                    GUILayout.Label(
                        useVerification.boolValue
                            ? verificationReady
                                ? "Verification: Ready"
                                : "Verification: Missing"
                            : "Verification: Off",
                        EditorStyles.miniLabel);
                }
            }
        }

        private void DrawProductsSection(SerializedProperty catalog)
        {
            _productList.Bind(catalog.objectReferenceValue as IAPCatalog);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorUiLayout.DrawSectionHeader("Product Catalog");

                if (EditorGUIUtility.currentViewWidth >=
                    CompactLayoutThreshold)
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        EditorGUILayout.PropertyField(
                            catalog,
                            CatalogContent);
                        DrawSelectCatalogButton(catalog);
                    }
                }
                else
                {
                    EditorGUILayout.PropertyField(
                        catalog,
                        CatalogContent);
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        GUILayout.FlexibleSpace();
                        DrawSelectCatalogButton(catalog);
                    }
                }

                if (catalog.objectReferenceValue == null)
                {
                    EditorGUILayout.HelpBox(
                        "Assign a Catalog or create one before adding products.",
                        MessageType.Warning);
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        GUILayout.FlexibleSpace();
                        if (EditorUiLayout.PrimaryButton(
                                "Create Catalog…",
                                tooltip:
                                    "Create and assign an IAP Catalog asset."))
                        {
                            CreateCatalog(catalog);
                        }
                    }
                }
                else if (_productList.Draw(
                             catalog.objectReferenceValue as IAPCatalog))
                {
                    RefreshValidation();
                }
            }
        }

        private static void DrawSelectCatalogButton(
            SerializedProperty catalog)
        {
            if (catalog.objectReferenceValue == null ||
                !EditorUiLayout.CompactButton(
                    "Select",
                    tooltip: "Reveal the assigned IAP Catalog."))
            {
                return;
            }

            Selection.activeObject = catalog.objectReferenceValue;
            EditorGUIUtility.PingObject(catalog.objectReferenceValue);
        }

        private void DrawFulfillmentSection(SerializedProperty processor)
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorUiLayout.DrawSectionHeader(
                    "Purchase Fulfillment",
                    "The project processor grants and persists each order " +
                    "idempotently before returning Fulfilled.");
                EditorGUILayout.PropertyField(
                    processor,
                    ProcessorFactoryContent);

                if (processor.objectReferenceValue == null)
                {
                    EditorGUILayout.HelpBox(
                        "Required. Select a project factory that creates the " +
                        "fulfillment processor with its runtime services, or " +
                        "generate an editable fail-closed script. Replace " +
                        "Deferred only after the game persists the grant " +
                        "idempotently.",
                        MessageType.Warning);
                }

                using (new EditorGUI.DisabledScope(
                           EditorApplication.isPlayingOrWillChangePlaymode))
                {
                    string buttonLabel =
                        processor.objectReferenceValue == null
                            ? "Set Up Processor…"
                            : "Change Processor…";

                    using (new EditorGUILayout.HorizontalScope())
                    {
                        GUILayout.FlexibleSpace();
                        if (EditorUiLayout.PrimaryButton(
                                buttonLabel,
                                tooltip:
                                    "Select an existing purchase processor " +
                                    "factory or generate a project-owned " +
                                    "implementation."))
                        {
                            IAPImplementationAssetCreator.ShowProcessorMenu(
                                _configuration,
                                "purchaseProcessor");
                        }
                    }
                }
            }
        }

        private void DrawVerificationSection(
            SerializedProperty useVerification,
            SerializedProperty verification)
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorUiLayout.DrawSectionHeader(
                    "Server Verification",
                    "Real store proof must verify before fulfillment.");
                EditorGUILayout.PropertyField(
                    useVerification,
                    UseVerificationContent);

                if (!useVerification.boolValue)
                {
                    EditorGUILayout.HelpBox(
                        "Disabled. Enable only after a project backend can " +
                        "verify real store proof. The Editor purchase " +
                        "simulator is verified locally and never calls the " +
                        "backend.",
                        MessageType.Info);
                    return;
                }

                EditorGUILayout.PropertyField(
                    verification,
                    VerificationFactoryContent);

                if (verification.objectReferenceValue == null)
                {
                    EditorGUILayout.HelpBox(
                        "Verification is enabled but no runtime backend " +
                        "adapter is assigned. Purchases must remain blocked.",
                        MessageType.Error);
                }
                else
                {
                    EditorGUILayout.HelpBox(
                        "Player flow: store proof -> backend verifier -> " +
                        "project fulfillment -> store confirmation. Invalid " +
                        "credentials or network failures remain Deferred: " +
                        "the entitlement is not granted and the store order " +
                        "is not confirmed. Editor simulator orders bypass " +
                        "only the backend verification step.",
                        MessageType.Info);
                }

                using (new EditorGUI.DisabledScope(
                           EditorApplication.isPlayingOrWillChangePlaymode))
                {
                    string buttonLabel =
                        verification.objectReferenceValue == null
                            ? "Set Up Verification…"
                            : "Change Verification…";

                    using (new EditorGUILayout.HorizontalScope())
                    {
                        GUILayout.FlexibleSpace();
                        if (EditorUiLayout.PrimaryButton(
                                buttonLabel,
                                tooltip:
                                    "Select an existing server verifier " +
                                    "factory or generate a project-owned " +
                                    "implementation."))
                        {
                            IAPImplementationAssetCreator
                                .ShowVerificationMenu(
                                    _configuration,
                                    "serverVerification");
                        }
                    }
                }
            }
        }

        private void DrawSettingsSection()
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorUiLayout.DrawSectionHeader(
                    "Store Settings",
                    "Timeouts and the active store surface.");
                EditorGUILayout.HelpBox(
                    "Editor purchases use the Unity Architect Purchase " +
                    "Simulator. Player builds use the platform store.",
                    MessageType.Info);
                EditorGUILayout.PropertyField(
                    _serializedConfiguration.FindProperty(
                        "initializationTimeoutSeconds"));
                EditorGUILayout.PropertyField(
                    _serializedConfiguration.FindProperty(
                        "callbackTimeoutSeconds"));
                SerializedProperty enablePurchaseWait = _serializedConfiguration.FindProperty("enablePurchaseWaitTimeout");
                EditorGUILayout.PropertyField(enablePurchaseWait);
                using (new EditorGUI.DisabledScope(!enablePurchaseWait.boolValue))
                {
                    EditorGUILayout.PropertyField(_serializedConfiguration.FindProperty("purchaseWaitTimeoutSeconds"));
                }
            }
        }

        private void DrawValidationMessages()
        {
            if (_validationMessages.Count == 0)
            {
                return;
            }

            EditorGUILayout.Space(6f);
            for (int index = 0;
                 index < _validationMessages.Count;
                 index++)
            {
                EditorGUILayout.HelpBox(
                    _validationMessages[index],
                    MessageType.Error);
            }
        }

        private void DrawFooter()
        {
            string status = _validationMessages.Count == 0
                ? "IAP configuration is valid."
                : $"{_validationMessages.Count} validation issue(s).";
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                EditorGUILayout.LabelField(
                    status,
                    EditorUiStyles.Status,
                    FooterStatusOptions);
                GUILayout.FlexibleSpace();
                if (GUILayout.Button(
                        "Validate",
                        EditorStyles.toolbarButton,
                        FooterActionOptions))
                {
                    RefreshValidation();
                }
            }
        }

        private void RefreshValidation()
        {
            _validationMessages.Clear();

            if (_configuration == null)
            {
                return;
            }

            try
            {
                _configuration.Validate();
            }
            catch (Exception exception)
            {
                _validationMessages.Add(exception.Message);
            }

            IAPCatalog catalog = _configuration.Catalog;

            if (catalog != null)
            {
                List<string> catalogMessages =
                    IAPCatalogEditorUtility.ValidateCatalog(catalog);

                for (int index = 0;
                     index < catalogMessages.Count;
                     index++)
                {
                    if (!_validationMessages.Contains(
                            catalogMessages[index]))
                    {
                        _validationMessages.Add(catalogMessages[index]);
                    }
                }
            }

            Repaint();
        }

        private void CreateConfiguration()
        {
            if (IsEditorBusy())
            {
                return;
            }

            string path = EditorUtility.SaveFilePanelInProject(
                "Create IAP Configuration",
                "IAPConfiguration",
                "asset",
                "Choose where to save the IAP Configuration.",
                GetDefaultDirectory());

            if (string.IsNullOrWhiteSpace(path))
            {
                return;
            }

            IAPConfiguration configuration =
                CreateInstance<IAPConfiguration>();
            AssetDatabase.CreateAsset(configuration, path);
            Undo.RegisterCreatedObjectUndo(
                configuration,
                "Create IAP Configuration");
            AssetDatabase.SaveAssets();
            RefreshNow();
            SelectConfiguration(configuration);
            Selection.activeObject = configuration;
        }

        private void CreateCatalog(SerializedProperty catalogProperty)
        {
            if (IsEditorBusy())
            {
                return;
            }

            string path = EditorUtility.SaveFilePanelInProject(
                "Create IAP Catalog",
                "IAPCatalog",
                "asset",
                "Choose where to save the IAP Catalog.",
                GetConfigurationDirectory());

            if (string.IsNullOrWhiteSpace(path))
            {
                return;
            }

            IAPCatalog catalog = CreateInstance<IAPCatalog>();
            AssetDatabase.CreateAsset(catalog, path);
            Undo.RegisterCreatedObjectUndo(catalog, "Create IAP Catalog");
            catalogProperty.objectReferenceValue = catalog;
            _serializedConfiguration.ApplyModifiedProperties();
            EditorUtility.SetDirty(_configuration);
            AssetDatabase.SaveAssets();
            IAPCatalogEditorUtility.Invalidate();
            RefreshValidation();
            Selection.activeObject = catalog;
        }

        private static bool IsEditorBusy()
        {
            return EditorApplication.isPlayingOrWillChangePlaymode ||
                   EditorApplication.isCompiling ||
                   EditorApplication.isUpdating;
        }

        private static string GetEditingLockMessage()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                return "Editing is locked while Play Mode is active or " +
                       "changing. Stop Play Mode to edit IAP settings.";
            }

            if (EditorApplication.isCompiling)
            {
                return "Editing is locked while scripts are compiling.";
            }

            return "Editing is temporarily locked while Unity refreshes " +
                   "project assets.";
        }

        private void OnProjectChanged()
        {
            _productList.InvalidateSnapshot();
            _refreshDueTime =
                EditorApplication.timeSinceStartup +
                ProjectChangeDebounceSeconds;
            EditorApplication.update -= RefreshWhenDue;
            EditorApplication.update += RefreshWhenDue;
        }

        private void OnUndoRedo()
        {
            _productList.InvalidateSnapshot();
            RefreshValidation();
        }

        private void RefreshWhenDue()
        {
            if (EditorApplication.timeSinceStartup < _refreshDueTime)
            {
                return;
            }

            EditorApplication.update -= RefreshWhenDue;
            RefreshNow();
        }

        private void RefreshNow()
        {
            string[] guids = AssetDatabase.FindAssets(
                "t:IAPConfiguration");
            List<IAPConfiguration> configurations =
                new List<IAPConfiguration>(guids.Length);

            for (int index = 0; index < guids.Length; index++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[index]);
                IAPConfiguration configuration =
                    AssetDatabase.LoadAssetAtPath<IAPConfiguration>(path);
                if (configuration != null)
                {
                    configurations.Add(configuration);
                }
            }

            configurations.Sort(
                (left, right) => string.Compare(
                    AssetDatabase.GetAssetPath(left),
                    AssetDatabase.GetAssetPath(right),
                    StringComparison.OrdinalIgnoreCase));
            _configurations = configurations.ToArray();

            if (!_selectionInitialized)
            {
                SelectConfiguration(_configuration != null
                    ? _configuration
                    : _configurations.Length == 1 ? _configurations[0] : null);
            }
            else
            {
                SelectConfiguration(_configuration);
            }

            Repaint();
        }

        private void SelectConfiguration(
            IAPConfiguration configuration)
        {
            _selectionInitialized = true;
            _configuration = configuration;
            _serializedConfiguration?.Dispose();
            _serializedConfiguration = configuration == null
                ? null
                : new SerializedObject(configuration);
            RefreshValidation();
        }

        private void SelectCatalogConfiguration(IAPCatalog catalog)
        {
            if (catalog == null)
            {
                return;
            }

            IAPConfiguration match = null;
            int matches = 0;
            foreach (IAPConfiguration configuration in _configurations)
            {
                if (configuration != null && configuration.Catalog == catalog)
                {
                    match = configuration;
                    matches++;
                }
            }
            if (matches == 1)
            {
                SelectConfiguration(match);
                return;
            }
            SelectConfiguration(null);

            EditorUtility.DisplayDialog(
                "IAP Catalog",
                "This Catalog does not have one unambiguous IAP Configuration. " +
                "Assign it from the Products tab to edit it in context.",
                "OK");
        }

        private string GetConfigurationDirectory()
        {
            if (_configuration == null)
            {
                return GetDefaultDirectory();
            }

            string path = AssetDatabase.GetAssetPath(_configuration);
            string directory = Path.GetDirectoryName(path);
            return string.IsNullOrWhiteSpace(directory)
                ? "Assets"
                : directory.Replace('\\', '/');
        }

        private static string GetDefaultDirectory()
        {
            string selectedPath = Selection.activeObject == null
                ? string.Empty
                : AssetDatabase.GetAssetPath(Selection.activeObject);

            if (string.IsNullOrWhiteSpace(selectedPath))
            {
                return "Assets";
            }

            if (AssetDatabase.IsValidFolder(selectedPath))
            {
                return selectedPath;
            }

            string directory = Path.GetDirectoryName(selectedPath);
            return string.IsNullOrWhiteSpace(directory)
                ? "Assets"
                : directory.Replace('\\', '/');
        }
    }

    [CustomEditor(typeof(IAPConfiguration))]
    internal sealed class IAPConfigurationEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            EditorGUILayout.Space(4f);

            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.FlexibleSpace();
                if (EditorUiLayout.PrimaryButton(
                        "Open IAP Manager",
                        128f))
                {
                    IAPManagerWindow.Open((IAPConfiguration)target);
                }
            }
        }
    }
}
