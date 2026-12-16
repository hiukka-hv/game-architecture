using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace UnityArchitect.Platforms.Unity.Optimization.Editor
{
    /// <summary>Editor window for analysing, planning, applying and restoring import optimizations.</summary>
    public sealed partial class OptimizerWindow : EditorWindow
    {
        private enum Page
        {
            Overview,
            Size,
            Analysis,
            Plan,
            Profiles,
            History
        }

        private readonly Dictionary<Page, Button> _tabs =
            new Dictionary<Page, Button>();
        private readonly HashSet<string> _approvedReviewChangeKeys =
            new HashSet<string>(StringComparer.Ordinal);

        private OptimizationPlatformResolver _platformResolver;
        private OptimizationAuditService _auditService;
        private OptimizationPlanBuilder _planBuilder;
        private OptimizationRestoreService _restoreService;
        private OptimizationApplyService _applyService;
        private OptimizationProjectConfig _config;
        private OptimizationModels.AnalysisResult _analysis;
        private OptimizationModels.OptimizationPlan _plan;
        private ObjectField _configField;
        private ScrollView _content;
        private Label _statusLabel;
        private Label _environmentLabel;
        private Label _footerLabel;
        private Button _analyzeButton;
        private Button _applyButton;
        private Button _applyApprovedButton;
        private Page _page;
        private bool _isBusy;
        private bool _isSnapshotStale;
        private bool _refreshScheduled;
        private const int RowsPerPage = 50;
        private int _findingPage;
        private int _planPage;
        private OptimizationSizeSnapshot.BuildMeasurement _buildBaseline;
        private string _sizeSearchText = string.Empty;

        [MenuItem("Tools/Unity Architect/Optimizer")]
        public static void Open()
        {
            OptimizerWindow window = GetWindow<OptimizerWindow>();
            window.titleContent = new GUIContent("Optimizer");
            window.minSize = new Vector2(820f, 540f);
            window.Show();
        }

        public void CreateGUI()
        {
            BuildServices();
            if (!BuildVisualTree() || !BindControls())
            {
                return;
            }

            LoadActiveConfig();
            RefreshEnvironment();
            SelectPage(Page.Overview);
            RefreshActions();
        }

        private void OnEnable()
        {
            titleContent = new GUIContent("Optimizer");
            minSize = new Vector2(820f, 540f);
            EditorApplication.projectChanged += ScheduleProjectRefresh;
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
        }

        private void OnDisable()
        {
            EditorApplication.projectChanged -= ScheduleProjectRefresh;
            EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
            EditorApplication.delayCall -= RunScheduledProjectRefresh;
            _refreshScheduled = false;
        }

        private void BuildServices()
        {
            _platformResolver = new OptimizationPlatformResolver();
            var ruleResolver = new OptimizationRuleResolver();
            var inventoryService =
                new OptimizationInventoryService(_platformResolver);
            _auditService = new OptimizationAuditService(
                inventoryService,
                ruleResolver);
            _planBuilder = new OptimizationPlanBuilder();
            _restoreService = new OptimizationRestoreService();
            _applyService = new OptimizationApplyService(_restoreService);
        }

        private bool BuildVisualTree()
        {
            rootVisualElement.Clear();
            string directory = GetScriptDirectory();
            VisualTreeAsset tree = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(
                $"{directory}/OptimizerWindow.uxml");
            StyleSheet style = AssetDatabase.LoadAssetAtPath<StyleSheet>(
                $"{directory}/OptimizerWindow.uss");

            if (tree == null)
            {
                rootVisualElement.Add(new HelpBox(
                    "OptimizerWindow.uxml could not be loaded.",
                    HelpBoxMessageType.Error));
                return false;
            }

            tree.CloneTree(rootVisualElement);
            if (style != null)
            {
                rootVisualElement.styleSheets.Add(style);
            }

            return true;
        }

        private bool BindControls()
        {
            _content = rootVisualElement.Q<ScrollView>("content");
            _statusLabel = rootVisualElement.Q<Label>("status-label");
            _environmentLabel =
                rootVisualElement.Q<Label>("environment-label");
            _footerLabel = rootVisualElement.Q<Label>("footer-label");
            _analyzeButton = rootVisualElement.Q<Button>("analyze-button");
            _applyButton = rootVisualElement.Q<Button>("apply-button");
            _applyApprovedButton = rootVisualElement.Q<Button>(
                "apply-approved-button");

            VisualElement configHost =
                rootVisualElement.Q<VisualElement>("config-field-host");
            if (_content == null || _statusLabel == null ||
                _environmentLabel == null || _footerLabel == null ||
                _analyzeButton == null || _applyButton == null ||
                _applyApprovedButton == null ||
                configHost == null ||
                rootVisualElement.Q<Button>("create-config-button") == null ||
                rootVisualElement.Q<Button>("select-config-button") == null ||
                rootVisualElement.Q<Button>("overview-tab") == null ||
                rootVisualElement.Q<Button>("size-tab") == null ||
                rootVisualElement.Q<Button>("analysis-tab") == null ||
                rootVisualElement.Q<Button>("plan-tab") == null ||
                rootVisualElement.Q<Button>("profiles-tab") == null ||
                rootVisualElement.Q<Button>("history-tab") == null)
            {
                ShowLayoutError();
                return false;
            }
            _configField = new ObjectField
            {
                objectType = typeof(OptimizationProjectConfig),
                allowSceneObjects = false
            };
            _configField.RegisterValueChangedCallback(
                change => SetConfig(
                    change.newValue as OptimizationProjectConfig));
            configHost?.Add(_configField);

            _analyzeButton.text = "Analyze / Preview Policy";
            _analyzeButton.clicked += AnalyzeProject;
            _applyButton.clicked += ApplySafeChanges;
            _applyApprovedButton.clicked += ApplyApprovedReviewChanges;
            rootVisualElement.Q<Button>("create-config-button").clicked +=
                CreateConfig;
            rootVisualElement.Q<Button>("select-config-button").clicked +=
                SelectConfig;

            BindTab(Page.Overview, "overview-tab");
            BindTab(Page.Size, "size-tab");
            BindTab(Page.Analysis, "analysis-tab");
            BindTab(Page.Plan, "plan-tab");
            BindTab(Page.Profiles, "profiles-tab");
            BindTab(Page.History, "history-tab");
            return true;
        }

        private void BindTab(Page page, string elementName)
        {
            Button button = rootVisualElement.Q<Button>(elementName);
            if (button == null)
            {
                throw new InvalidOperationException(
                    $"Optimizer layout is missing '{elementName}'.");
            }

            _tabs[page] = button;
            button.clicked += () => SelectPage(page);
        }

        private void LoadActiveConfig()
        {
            if (!OptimizationProjectConfig.TryGetActive(out OptimizationProjectConfig config))
            {
                // A project that ships exactly one config uses it without a manual selection step.
                List<OptimizationProjectConfig> configs = OptimizationProjectConfig.FindProjectConfigs();
                config = configs.Count == 1 ? configs[0] : null;
            }

            SetConfig(config);
        }

        private void SetConfig(OptimizationProjectConfig config)
        {
            _config = config;
            if (_config != null)
            {
                _config.EnsureDefaults();
                _config.SetAsActive();
                // Import automation skips assets while the active config is dirty, so a migration is saved at once.
                AssetDatabase.SaveAssetIfDirty(_config);
            }
            else
            {
                OptimizationProjectConfig.ClearActive();
            }

            if (_configField != null)
            {
                _configField.SetValueWithoutNotify(_config);
            }

            _analysis = null;
            _plan = null;
            _approvedReviewChangeKeys.Clear();
            _isSnapshotStale = false;
            _sizeSearchText = string.Empty;
            SetStatus(_config == null
                ? "Create or select a project config to begin."
                : "Ready. Analyze the project to build a fresh snapshot.");
            RefreshActions();
            DrawPage();
        }

        private void SelectPage(Page page)
        {
            _page = page;
            foreach (KeyValuePair<Page, Button> pair in _tabs)
            {
                pair.Value.EnableInClassList(
                    "selected",
                    pair.Key == _page);
            }

            DrawPage();
        }
    }
}
