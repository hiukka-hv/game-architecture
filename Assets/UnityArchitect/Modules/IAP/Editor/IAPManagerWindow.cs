using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.IAP.Editor
{
    public sealed class IAPManagerWindow : EditorWindow
    {
        private const string MenuPath =
            "Tools/Unity Architect/IAP/IAP Manager";
        private const double ProjectChangeDebounceSeconds = 0.25d;

        private enum ManagerTab
        {
            Products,
            Fulfillment,
            Verification,
            Settings
        }

        private IAPConfiguration[] _configurations =
            Array.Empty<IAPConfiguration>();
        private IAPConfiguration _configuration;
        private SerializedObject _serializedConfiguration;
        private readonly IAPProductListGUI _productList =
            new IAPProductListGUI();
        private List<string> _validationMessages = new List<string>();
        private Vector2 _scroll;
        private ManagerTab _selectedTab;
        private double _refreshDueTime;

        [MenuItem(MenuPath)]
        public static void Open()
        {
            IAPManagerWindow window =
                GetWindow<IAPManagerWindow>("IAP Manager");
            window.minSize = new Vector2(760f, 520f);
        }

        public static void Open(IAPConfiguration configuration)
        {
            IAPManagerWindow window =
                GetWindow<IAPManagerWindow>("IAP Manager");
            window.minSize = new Vector2(760f, 520f);
            window.SelectConfiguration(configuration);
        }

        public static void Open(IAPCatalog catalog)
        {
            IAPManagerWindow window =
                GetWindow<IAPManagerWindow>("IAP Manager");
            window.minSize = new Vector2(760f, 520f);
            window.RefreshNow();
            window.SelectCatalogConfiguration(catalog);
            window._selectedTab = ManagerTab.Products;
            window.Show();
            window.Focus();
        }

        private void OnEnable()
        {
            EditorApplication.projectChanged += OnProjectChanged;
            RefreshNow();
        }

        private void OnDisable()
        {
            EditorApplication.projectChanged -= OnProjectChanged;
            EditorApplication.update -= RefreshWhenDue;
        }

        private void OnGUI()
        {
            EditorGUILayout.Space(6f);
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

            string[] tabs =
            {
                "Products",
                "Fulfillment",
                "Verification",
                "Settings"
            };
            _selectedTab = (ManagerTab)GUILayout.Toolbar(
                (int)_selectedTab,
                tabs,
                GUILayout.Height(24f));
            EditorGUILayout.Space(4f);

            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            DrawConfiguration();
            EditorGUILayout.EndScrollView();
            DrawFooter();
        }

        private void DrawConfigurationBar()
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField(
                    "IAP Configuration",
                    EditorStyles.boldLabel,
                    GUILayout.Width(116f));
                EditorGUI.BeginChangeCheck();
                IAPConfiguration selected =
                    (IAPConfiguration)EditorGUILayout.ObjectField(
                        _configuration,
                        typeof(IAPConfiguration),
                        false);

                if (EditorGUI.EndChangeCheck())
                {
                    SelectConfiguration(selected);
                }

                if (GUILayout.Button(
                        "Create",
                        GUILayout.Width(60f)))
                {
                    CreateConfiguration();
                }

                using (new EditorGUI.DisabledScope(_configuration == null))
                {
                    if (GUILayout.Button(
                            "Ping",
                            GUILayout.Width(48f)))
                    {
                        Selection.activeObject = _configuration;
                        EditorGUIUtility.PingObject(_configuration);
                    }
                }

                if (_configurations.Length > 1 &&
                    GUILayout.Button(
                        "Next",
                        GUILayout.Width(48f)))
                {
                    int index = Array.IndexOf(
                        _configurations,
                        _configuration);
                    SelectConfiguration(
                        _configurations[
                            (index + 1) % _configurations.Length]);
                }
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

            DrawSetupSummary(catalog, processor, useVerification, verification);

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

            DrawValidationMessages();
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

            using (new EditorGUILayout.HorizontalScope(EditorStyles.helpBox))
            {
                GUILayout.Label(
                    catalogAsset == null
                        ? "Catalog: Missing"
                        : $"Products: {productCount}",
                    EditorStyles.miniBoldLabel);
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

        private void DrawProductsSection(SerializedProperty catalog)
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField(
                    "Product Catalog",
                    EditorStyles.largeLabel);
                EditorGUILayout.LabelField(
                    "Stable app IDs map to optional store IDs. Blank store " +
                    "IDs use the Product ID.",
                    EditorStyles.wordWrappedMiniLabel);

                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.PropertyField(
                        catalog,
                        new GUIContent("Catalog"));

                    if (catalog.objectReferenceValue != null &&
                        GUILayout.Button("Select", GUILayout.Width(58f)))
                    {
                        Selection.activeObject =
                            catalog.objectReferenceValue;
                        EditorGUIUtility.PingObject(
                            catalog.objectReferenceValue);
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
                        if (GUILayout.Button(
                                "Create Catalog...",
                                GUILayout.Width(112f)))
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

        private void DrawFulfillmentSection(SerializedProperty processor)
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField(
                    "Purchase Fulfillment",
                    EditorStyles.largeLabel);
                EditorGUILayout.LabelField(
                    "The project processor grants and persists each order " +
                    "idempotently before returning Fulfilled.",
                    EditorStyles.wordWrappedMiniLabel);
                EditorGUILayout.PropertyField(
                    processor,
                    new GUIContent("Processor Factory"));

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
                            ? "Create / Generate Processor Factory..."
                            : "Replace / Create Processor Factory...";

                    using (new EditorGUILayout.HorizontalScope())
                    {
                        GUILayout.FlexibleSpace();
                        if (GUILayout.Button(
                                buttonLabel,
                                GUILayout.Width(224f)))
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
                EditorGUILayout.LabelField(
                    "Server Verification",
                    EditorStyles.largeLabel);
                EditorGUILayout.PropertyField(
                    useVerification,
                    new GUIContent("Use Server Verification"));

                if (!useVerification.boolValue)
                {
                    EditorGUILayout.HelpBox(
                        "Disabled. Enable only after a project backend can " +
                        "verify real store proof. Editor simulations contain " +
                        "no real receipt; the verifier must defer them before " +
                        "calling the backend.",
                        MessageType.Info);
                    return;
                }

                EditorGUILayout.PropertyField(
                    verification,
                    new GUIContent("Verification Factory"));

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
                        "Flow: store proof -> backend verifier -> project " +
                        "fulfillment -> store confirmation. Deferred or " +
                        "Rejected never grants or confirms the order.",
                        MessageType.Info);
                }

                using (new EditorGUI.DisabledScope(
                           EditorApplication.isPlayingOrWillChangePlaymode))
                {
                    string buttonLabel =
                        verification.objectReferenceValue == null
                            ? "Create / Generate Verification Factory..."
                            : "Replace / Create Verification Factory...";

                    using (new EditorGUILayout.HorizontalScope())
                    {
                        GUILayout.FlexibleSpace();
                        if (GUILayout.Button(
                                buttonLabel,
                                GUILayout.Width(234f)))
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
                EditorGUILayout.LabelField(
                    "Store Settings",
                    EditorStyles.largeLabel);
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
            EditorGUILayout.Space(4f);
            using (new EditorGUILayout.HorizontalScope(EditorStyles.helpBox))
            {
                string status = _validationMessages.Count == 0
                    ? "IAP configuration is valid."
                    : $"{_validationMessages.Count} validation issue(s).";
                EditorGUILayout.LabelField(status, EditorStyles.miniLabel);
                GUILayout.FlexibleSpace();
                if (GUILayout.Button("Validate", GUILayout.Width(72f)))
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

        private void OnProjectChanged()
        {
            _refreshDueTime =
                EditorApplication.timeSinceStartup +
                ProjectChangeDebounceSeconds;
            EditorApplication.update -= RefreshWhenDue;
            EditorApplication.update += RefreshWhenDue;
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

            if (_configuration == null ||
                Array.IndexOf(_configurations, _configuration) < 0)
            {
                SelectConfiguration(
                    _configurations.Length == 0
                        ? null
                        : _configurations[0]);
            }
            else
            {
                RefreshValidation();
            }

            Repaint();
        }

        private void SelectConfiguration(
            IAPConfiguration configuration)
        {
            _configuration = configuration;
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

            for (int index = 0; index < _configurations.Length; index++)
            {
                IAPConfiguration configuration = _configurations[index];

                if (configuration != null &&
                    configuration.Catalog == catalog)
                {
                    SelectConfiguration(configuration);
                    return;
                }
            }

            EditorUtility.DisplayDialog(
                "IAP Catalog",
                "This Catalog is not assigned to an IAP Configuration. " +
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
                if (GUILayout.Button(
                        "Open IAP Manager",
                        GUILayout.Width(128f)))
                {
                    IAPManagerWindow.Open((IAPConfiguration)target);
                }
            }
        }
    }
}
