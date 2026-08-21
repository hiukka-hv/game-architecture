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

        private IAPConfiguration[] _configurations =
            Array.Empty<IAPConfiguration>();
        private IAPConfiguration _configuration;
        private SerializedObject _serializedConfiguration;
        private readonly IAPProductListGUI _productList =
            new IAPProductListGUI();
        private List<string> _validationMessages = new List<string>();
        private Vector2 _scroll;
        private bool _showAdvanced;
        private double _refreshDueTime;

        [MenuItem(MenuPath)]
        public static void Open()
        {
            IAPManagerWindow window =
                GetWindow<IAPManagerWindow>("IAP Manager");
            window.minSize = new Vector2(640f, 480f);
        }

        public static void Open(IAPConfiguration configuration)
        {
            IAPManagerWindow window =
                GetWindow<IAPManagerWindow>("IAP Manager");
            window.minSize = new Vector2(640f, 480f);
            window.SelectConfiguration(configuration);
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
            DrawHeader();
            DrawConfigurationSelection();

            if (_configuration == null ||
                _serializedConfiguration == null)
            {
                EditorGUILayout.HelpBox(
                    "Create an IAP Configuration to define the Catalog, " +
                    "fulfillment and optional server verification.",
                    MessageType.Info);
                return;
            }

            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            DrawConfiguration();
            EditorGUILayout.EndScrollView();
        }

        private static void DrawHeader()
        {
            EditorGUILayout.Space(6f);
            EditorGUILayout.LabelField(
                "Unity Architect IAP",
                EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "The Catalog owns store products. The Purchase Processor " +
                "owns idempotent game fulfillment. Only Fulfilled confirms " +
                "a pending store order.",
                MessageType.Info);
        }

        private void DrawConfigurationSelection()
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                GUILayout.Label("Configuration", GUILayout.Width(88f));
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
                        EditorStyles.toolbarButton,
                        GUILayout.Width(52f)))
                {
                    CreateConfiguration();
                }

                using (new EditorGUI.DisabledScope(_configuration == null))
                {
                    if (GUILayout.Button(
                            "Ping",
                            EditorStyles.toolbarButton,
                            GUILayout.Width(44f)))
                    {
                        Selection.activeObject = _configuration;
                        EditorGUIUtility.PingObject(_configuration);
                    }
                }

                if (_configurations.Length > 1 &&
                    GUILayout.Button(
                        "Next",
                        EditorStyles.toolbarButton,
                        GUILayout.Width(44f)))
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

            EditorGUILayout.Space(6f);
            DrawSetupSummary(catalog, processor, useVerification, verification);
            DrawCatalogSection(catalog);

            IAPCatalog catalogAsset =
                catalog.objectReferenceValue as IAPCatalog;
            if (_productList.Draw(catalogAsset))
            {
                RefreshValidation();
            }

            DrawFulfillmentSection(processor);
            DrawVerificationSection(useVerification, verification);
            DrawAdvancedSection();

            if (_serializedConfiguration.ApplyModifiedProperties())
            {
                EditorUtility.SetDirty(_configuration);
                RefreshValidation();
            }

            DrawValidationSection();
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

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField(
                    "Setup Summary",
                    EditorStyles.boldLabel);
                EditorGUILayout.LabelField(
                    "Catalog",
                    catalogAsset == null ? "Missing" : catalogAsset.name);
                EditorGUILayout.LabelField(
                    "Products",
                    productCount.ToString());
                EditorGUILayout.LabelField(
                    "Purchase Processor",
                    processor.objectReferenceValue == null
                        ? "Missing"
                        : processor.objectReferenceValue.name);
                EditorGUILayout.LabelField(
                    "Server Verification",
                    useVerification.boolValue
                        ? verificationReady ? "Ready" : "Missing"
                        : "Disabled");
            }
        }

        private void DrawCatalogSection(SerializedProperty catalog)
        {
            EditorGUILayout.Space(6f);
            EditorGUILayout.LabelField("Catalog", EditorStyles.boldLabel);
            EditorGUILayout.PropertyField(catalog);

            if (catalog.objectReferenceValue == null)
            {
                if (GUILayout.Button("Create Catalog..."))
                {
                    CreateCatalog(catalog);
                }
            }
            else if (GUILayout.Button("Ping Catalog"))
            {
                Selection.activeObject = catalog.objectReferenceValue;
                EditorGUIUtility.PingObject(catalog.objectReferenceValue);
            }
        }

        private void DrawFulfillmentSection(SerializedProperty processor)
        {
            EditorGUILayout.Space(8f);
            EditorGUILayout.LabelField(
                "Purchase Fulfillment",
                EditorStyles.boldLabel);
            EditorGUILayout.PropertyField(
                processor,
                new GUIContent("Purchase Processor"));

            if (processor.objectReferenceValue == null)
            {
                EditorGUILayout.HelpBox(
                    "Required. Create an asset from an existing project " +
                    "implementation, or generate an editable fail-closed " +
                    "script. Replace Deferred only after the game saves " +
                    "the grant idempotently.",
                    MessageType.Warning);
            }

            using (new EditorGUI.DisabledScope(
                       EditorApplication.isPlayingOrWillChangePlaymode))
            {
                string buttonLabel =
                    processor.objectReferenceValue == null
                        ? "Create / Generate Processor..."
                        : "Replace / Create Processor...";

                if (GUILayout.Button(buttonLabel))
                {
                    IAPImplementationAssetCreator.ShowProcessorMenu(
                        _configuration,
                        "purchaseProcessor");
                }
            }
        }

        private void DrawVerificationSection(
            SerializedProperty useVerification,
            SerializedProperty verification)
        {
            EditorGUILayout.Space(8f);
            EditorGUILayout.LabelField(
                "Server Verification",
                EditorStyles.boldLabel);
            EditorGUILayout.PropertyField(
                useVerification,
                new GUIContent("Use Server Verification"));

            if (!useVerification.boolValue)
            {
                EditorGUILayout.HelpBox(
                    "Optional. Enable only when a project backend verifies " +
                    "store proof. Secrets never belong in the Unity asset.",
                    MessageType.Info);
                return;
            }

            EditorGUILayout.PropertyField(
                verification,
                new GUIContent("Verification Asset"));

            if (verification.objectReferenceValue == null)
            {
                EditorGUILayout.HelpBox(
                    "Verification is enabled but no backend adapter is " +
                    "assigned.",
                    MessageType.Error);
            }

            using (new EditorGUI.DisabledScope(
                       EditorApplication.isPlayingOrWillChangePlaymode))
            {
                string buttonLabel =
                    verification.objectReferenceValue == null
                        ? "Create / Generate Verification..."
                        : "Replace / Create Verification...";

                if (GUILayout.Button(buttonLabel))
                {
                    IAPImplementationAssetCreator.ShowVerificationMenu(
                        _configuration,
                        "serverVerification");
                }
            }
        }

        private void DrawAdvancedSection()
        {
            EditorGUILayout.Space(8f);
            _showAdvanced = EditorGUILayout.Foldout(
                _showAdvanced,
                "Advanced Store Timeouts",
                true);

            if (!_showAdvanced)
            {
                return;
            }

            EditorGUI.indentLevel++;
            EditorGUILayout.PropertyField(
                _serializedConfiguration.FindProperty(
                    "initializationTimeoutSeconds"));
            EditorGUILayout.PropertyField(
                _serializedConfiguration.FindProperty(
                    "callbackTimeoutSeconds"));
            EditorGUI.indentLevel--;
        }

        private void DrawValidationSection()
        {
            EditorGUILayout.Space(10f);
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField(
                    "Validation",
                    EditorStyles.boldLabel);
                if (GUILayout.Button("Refresh", GUILayout.Width(72f)))
                {
                    RefreshValidation();
                }
            }

            if (_validationMessages.Count == 0)
            {
                EditorGUILayout.HelpBox(
                    "Configuration, Catalog, fulfillment and timeout " +
                    "settings are valid.",
                    MessageType.Info);
                return;
            }

            for (int index = 0;
                 index < _validationMessages.Count;
                 index++)
            {
                EditorGUILayout.HelpBox(
                    _validationMessages[index],
                    MessageType.Error);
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
            EditorGUILayout.Space(8f);

            if (GUILayout.Button("Open IAP Manager", GUILayout.Height(28f)))
            {
                IAPManagerWindow.Open((IAPConfiguration)target);
            }
        }
    }
}
