using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;

namespace UnityArchitect.Platforms.Unity.IAP.Editor
{
    public sealed partial class IAPManagerWindow : EditorWindow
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
            EditorUiLayout.DrawPageHeader("IAP Manager", "Configure products, fulfillment and purchase verification.");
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
                EditorGUILayout.HelpBox(GetEditingLockMessage(), MessageType.Info);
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
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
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
                EditorGUILayout.LabelField("IAP Configuration", EditorStyles.boldLabel, ConfigurationLabelOptions);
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
                : (IAPConfiguration)EditorGUILayout.ObjectField(_configuration, typeof(IAPConfiguration), false);

            if (EditorGUI.EndChangeCheck())
            {
                SelectConfiguration(selected);
            }
        }

        private void DrawConfigurationActions()
        {
            using (EditorUiProperty.AuthoringBusyScope())
            {
                if (EditorUiLayout.CompactButton("Create", tooltip: "Create an IAP Configuration asset."))
                {
                    CreateConfiguration();
                }
            }

            using (new EditorGUI.DisabledScope(_configuration == null))
            {
                if (EditorUiLayout.CompactButton("Ping", tooltip: "Reveal the selected configuration."))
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
                int index = Array.IndexOf(_configurations, _configuration);
                SelectConfiguration(_configurations[ (index + 1) % _configurations.Length]);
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
                    if (!_validationMessages.Contains(catalogMessages[index]))
                    {
                        _validationMessages.Add(catalogMessages[index]);
                    }
                }
            }

            Repaint();
        }

        private static bool IsEditorBusy()
        {
            return EditorUiProperty.IsAuthoringBusy();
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
            string[] guids = AssetDatabase.FindAssets("t:IAPConfiguration");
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
    }
}
