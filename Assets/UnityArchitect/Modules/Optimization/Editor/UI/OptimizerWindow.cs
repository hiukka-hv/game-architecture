using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace UnityArchitect.Platforms.Unity.Optimization.Editor
{
    public sealed class OptimizerWindow : EditorWindow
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
            OptimizationProjectConfig.TryGetActive(
                out OptimizationProjectConfig config);
            SetConfig(config);
        }

        private void SetConfig(OptimizationProjectConfig config)
        {
            _config = config;
            if (_config != null)
            {
                _config.EnsureDefaults();
                _config.SetAsActive();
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

        private void AnalyzeProject()
        {
            if (_config == null || IsEditorBusy())
            {
                return;
            }

            Execute(
                "Analyzing project assets...",
                () =>
                {
                    OptimizationModels.AnalysisResult analysis;
                    try
                    {
                        analysis = _auditService.Analyze(_config,
                            (path, progress) => EditorUtility.DisplayCancelableProgressBar(
                                "Analyzing assets", path, progress));
                    }
                    finally
                    {
                        EditorUtility.ClearProgressBar();
                    }
                    _analysis = analysis;
                    _findingPage = 0;
                    _planPage = 0;
                    _plan = _planBuilder.Build(_analysis);
                    _approvedReviewChangeKeys.Clear();
                    _isSnapshotStale = false;
                    SetStatus(
                        $"Analysis complete: {_analysis.Findings.Count} " +
                        $"finding(s), {_plan?.Changes.Count ?? 0} planned " +
                        "field change(s).");
                    SelectPage(Page.Analysis);
                });
        }

        private void ApplySafeChanges()
        {
            if (_plan == null || _plan.Changes.Count == 0 || IsEditorBusy())
            {
                return;
            }

            int safeCount = CountSafeChanges();
            if (safeCount == 0)
            {
                SetStatus(
                    "No Safe changes are available. Review-required items " +
                    "must be changed deliberately.");
                return;
            }

            bool confirmed = EditorUtility.DisplayDialog(
                "Apply Safe Optimization Changes",
                $"Apply {safeCount} Safe importer change(s)? A restore " +
                "point is created first.",
                "Apply",
                "Cancel");
            if (!confirmed)
            {
                return;
            }

            Execute(
                "Applying safe changes...",
                () =>
                {
                    OptimizationModels.OptimizationApplyResult result =
                        _applyService.ApplySafe(_plan);
                    SetStatus(result.Message);
                    if (result.Status ==
                        OptimizationModels.OptimizationApplyStatus.Succeeded)
                    {
                        _analysis = null;
                        _plan = null;
                        _approvedReviewChangeKeys.Clear();
                        _isSnapshotStale = true;
                        SelectPage(Page.History);
                    }
                    else if (!result.IsSuccess)
                    {
                        _isSnapshotStale = true;
                    }
                });
        }

        private void ApplyApprovedReviewChanges()
        {
            if (_plan == null || _plan.Changes.Count == 0 || IsEditorBusy())
            {
                return;
            }

            int approvedCount = CountApprovedReviewChanges();
            if (approvedCount == 0)
            {
                SetStatus(
                    "Select one or more Review Required field changes " +
                    "before applying them.");
                return;
            }

            bool confirmed = EditorUtility.DisplayDialog(
                "Apply Approved Optimization Changes",
                $"Apply {approvedCount} explicitly approved Review Required " +
                $"field change(s) for {_plan.Platform.DisplayName}? " +
                $"{GetApprovedReviewScopeSummary()} A restore point is " +
                "created first.",
                "Apply",
                "Cancel");
            if (!confirmed)
            {
                return;
            }

            var selectionKeys = new List<string>(
                _approvedReviewChangeKeys);
            Execute(
                "Applying approved reviewed changes...",
                () =>
                {
                    OptimizationModels.OptimizationApplyResult result =
                        _applyService.ApplyApprovedReviewChanges(
                            _plan,
                            selectionKeys);
                    SetStatus(result.Message);
                    if (result.Status ==
                        OptimizationModels.OptimizationApplyStatus.Succeeded)
                    {
                        _analysis = null;
                        _plan = null;
                        _approvedReviewChangeKeys.Clear();
                        _isSnapshotStale = true;
                        SelectPage(Page.History);
                    }
                    else if (!result.IsSuccess)
                    {
                        _isSnapshotStale = true;
                    }
                });
        }

        private void CreateConfig()
        {
            if (IsEditorBusy())
            {
                return;
            }

            string path = EditorUtility.SaveFilePanelInProject(
                "Create Optimization Project Config",
                "OptimizationProjectConfig",
                "asset",
                "Choose a project-owned location for the optimizer config.");
            if (string.IsNullOrEmpty(path))
            {
                return;
            }

            OptimizationProjectConfig config =
                CreateInstance<OptimizationProjectConfig>();
            config.EnsureDefaults();
            AssetDatabase.CreateAsset(config, path);
            AssetDatabase.SaveAssets();
            Selection.activeObject = config;
            EditorGUIUtility.PingObject(config);
            SetConfig(config);
        }

        private void SelectConfig()
        {
            if (_config == null)
            {
                return;
            }

            Selection.activeObject = _config;
            EditorGUIUtility.PingObject(_config);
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

        private void DrawPage()
        {
            if (_content == null)
            {
                return;
            }

            _content.Clear();
            switch (_page)
            {
                case Page.Overview:
                    DrawOverview();
                    break;
                case Page.Size:
                    DrawSize();
                    break;
                case Page.Analysis:
                    DrawAnalysis();
                    break;
                case Page.Plan:
                    DrawPlan();
                    break;
                case Page.Profiles:
                    DrawProfiles();
                    break;
                case Page.History:
                    DrawHistory();
                    break;
                default:
                    throw new ArgumentOutOfRangeException();
            }
        }

        private void DrawOverview()
        {
            AddPageTitle("Overview");
            if (_analysis == null)
            {
                AddEmpty(
                    "No snapshot yet. Analyze Project captures textures, " +
                    "audio, importer state, and the latest BuildReport.");
                DrawEvidence();
                return;
            }

            VisualElement cards = new VisualElement();
            cards.AddToClassList("summary-row");
            AddSummaryCard(
                cards,
                _analysis.Snapshot.Assets.Count.ToString(),
                "Assets analyzed");
            AddSummaryCard(
                cards,
                _analysis.Findings.Count.ToString(),
                "Findings");
            AddSummaryCard(
                cards,
                CountSafeChanges().ToString(),
                "Safe changes");
            AddSummaryCard(
                cards,
                CountApprovedReviewChanges().ToString(),
                "Approved review changes");
            AddSummaryCard(
                cards,
                (_plan?.Changes.Count ?? 0).ToString(),
                "Field changes planned");
            OptimizationSizeSnapshot size = _analysis.SizeSnapshot;
            if (size != null)
            {
                AddSummaryCard(
                    cards,
                    FormatBytes(size.SourceBytes),
                    "Source files · Calculated");
                AddSummaryCard(
                    cards,
                    size.NativeMemoryBytes > 0L
                        ? FormatBytes(size.NativeMemoryBytes)
                        : "Unavailable",
                    "Editor native memory · Measured");
                AddSummaryCard(
                    cards,
                    size.Build.IsAvailable && size.Build.MatchesTarget
                        ? FormatBytes(size.Build.TotalBytes)
                        : "Unavailable",
                    "Build output · Measured");
            }
            _content.Add(cards);

            Label captured = new Label(
                $"Snapshot: {_analysis.Snapshot.CapturedAtUtc:u} · " +
                $"{_analysis.Snapshot.UnityVersion} · " +
                $"{_analysis.Snapshot.Platform.DisplayName}");
            captured.AddToClassList("muted-label");
            _content.Add(captured);
            DrawEvidence();
        }

        private void DrawSize()
        {
            AddPageTitle("Size Intelligence");
            OptimizationSizeSnapshot size = _analysis?.SizeSnapshot;
            if (size == null)
            {
                AddEmpty(
                    "Analyze Project to capture source size, Editor native " +
                    "memory, imported estimates, and BuildReport evidence.");
                return;
            }

            VisualElement cards = new VisualElement();
            cards.AddToClassList("summary-row");
            AddSummaryCard(
                cards,
                FormatBytes(size.SourceBytes),
                "Source files · Calculated");
            AddSummaryCard(
                cards,
                size.NativeMemoryBytes > 0L
                    ? FormatBytes(size.NativeMemoryBytes)
                    : "Unavailable",
                "Editor native memory · Measured");
            AddSummaryCard(
                cards,
                FormatBytes(size.EstimatedImportedBytes),
                "Texture payload subtotal · Estimated");
            bool hasPackedDetails = size.Build.IsAvailable &&
                                    size.Build.MatchesTarget &&
                                    size.Build.HasPackedAssetDetails;
            AddSummaryCard(
                cards,
                hasPackedDetails
                    ? FormatBytes(size.MappedPackedBytes)
                    : "Unavailable",
                "Packed contribution · Measured");
            bool hasMatchingBuild = size.Build.IsAvailable &&
                                    size.Build.MatchesTarget;
            AddSummaryCard(
                cards,
                hasMatchingBuild
                    ? FormatBytes(size.Build.TotalBytes)
                    : "Unavailable",
                "Build output · Measured");
            _content.Add(cards);

            _content.Add(new HelpBox(
                size.Build.Status,
                hasMatchingBuild
                    ? HelpBoxMessageType.Info
                    : HelpBoxMessageType.Warning));
            if (size.Build.IsAvailable)
            {
                Label report = new Label(
                    $"Report: {size.Build.SourceLabel} · " +
                    $"Target {size.Build.Target} · " +
                    $"{size.Build.BuildEndedAtUtc:u}");
                report.AddToClassList("muted-label");
                _content.Add(report);
            }

            _content.Add(new HelpBox(
                "Texture payload uses the imported Editor graphics format and mip levels; " +
                "it excludes CPU copies, driver overhead and build compression. Audio encoded size " +
                "requires a detailed build. The subtotal covers textures with a known format only.",
                HelpBoxMessageType.Info));
            DrawBuildComparison(size.Build);
            DrawBudgetStatus(size);
            var search = new TextField("Filter assets");
            search.SetValueWithoutNotify(_sizeSearchText);
            _content.Add(search);
            var rows = new VisualElement();
            _content.Add(rows);
            search.RegisterValueChangedCallback(
                change =>
                {
                    _sizeSearchText = change.newValue ?? string.Empty;
                    DrawSizeAssetRows(rows, size);
                });
            DrawSizeAssetRows(rows, size);
        }

        private void DrawBuildComparison(OptimizationSizeSnapshot.BuildMeasurement current)
        {
            Button capture = new Button(() =>
            {
                _buildBaseline = current;
                DrawPage();
            }) { text = "Use This Build as Baseline" };
            capture.SetEnabled(current.IsAvailable && current.MatchesTarget && !_isSnapshotStale);
            _content.Add(capture);
            if (_buildBaseline == null)
            {
                _content.Add(new Label("Capture a baseline, apply reviewed changes, rebuild, then Analyze again."));
                return;
            }
            string text;
            if (OptimizationSizeSnapshot.TryCompareBuilds(
                    _buildBaseline, current, out long savedBytes, out string reason))
            {
                text = $"Baseline {_buildBaseline.BuildEndedAtUtc:u}: " +
                       FormatBytes(_buildBaseline.TotalBytes) + " → " + FormatBytes(current.TotalBytes) +
                       (savedBytes >= 0L ? " · Reduced by " : " · Increased by ") +
                       FormatBytes(Math.Abs(savedBytes)) +
                       ". Use identical build settings and content for a controlled comparison. " +
                       "This measures build output only; check quality, memory and loading separately.";
            }
            else
            {
                text = reason;
            }
            _content.Add(new HelpBox(text, HelpBoxMessageType.Info));
        }

        private void DrawBudgetStatus(OptimizationSizeSnapshot size)
        {
            OptimizationSizeSnapshot.Budget budget = size.ActiveBudget;
            string message;
            if (!budget.IsConfigured)
            {
                message = "No size budget is configured for this target. " +
                          "Add one in Profiles & Rules when you want CI-style " +
                          "threshold warnings.";
            }
            else if (!budget.IsEnabled)
            {
                message = $"Budget '{budget.ConfiguredPlatformId}' is " +
                          "configured with all limits disabled (0 MB).";
            }
            else
            {
                string match = budget.IsExactMatch
                    ? "exact target"
                    : "wildcard fallback";
                message = $"Active budget: {budget.ConfiguredPlatformId} " +
                          $"({match}). Limits use 1 MB = 1,048,576 bytes. " +
                          BuildBudgetEvaluation(size);
            }

            Label label = new Label(message);
            label.AddToClassList("muted-label");
            _content.Add(label);
        }

        private static string BuildBudgetEvaluation(
            OptimizationSizeSnapshot size)
        {
            OptimizationSizeSnapshot.Budget budget = size.ActiveBudget;
            OptimizationSizeSnapshot.BuildMeasurement build = size.Build;
            if (!build.IsAvailable || !build.MatchesTarget)
            {
                return "Evaluation unavailable until a matching successful " +
                       "build exists.";
            }

            var metrics = new List<string>();
            if (budget.TotalBuildBytes > 0L)
            {
                metrics.Add(FormatBudgetComparison(
                    "Build",
                    build.TotalBytes,
                    budget.TotalBuildBytes));
            }

            bool needsPacked = budget.TextureTotalBytes > 0L ||
                               budget.AudioTotalBytes > 0L ||
                               budget.SingleAssetBytes > 0L;
            if (needsPacked && !build.HasPackedAssetDetails)
            {
                metrics.Add("Packed limits unavailable (detailed report " +
                            "required)");
                return "Measured status: " + string.Join(" · ", metrics);
            }

            long textureBytes = 0L;
            long audioBytes = 0L;
            long largestAssetBytes = 0L;
            for (int index = 0; index < size.Assets.Count; index++)
            {
                OptimizationSizeSnapshot.AssetEntry entry =
                    size.Assets[index];
                if (!entry.HasPackedMeasurement)
                {
                    continue;
                }

                largestAssetBytes = Math.Max(
                    largestAssetBytes,
                    entry.PackedBytes);
                if (entry.AssetKind == OptimizationModels.AssetKind.Texture)
                {
                    textureBytes = AddSizeBytes(
                        textureBytes,
                        entry.PackedBytes);
                }
                else if (entry.AssetKind ==
                         OptimizationModels.AssetKind.Audio)
                {
                    audioBytes = AddSizeBytes(
                        audioBytes,
                        entry.PackedBytes);
                }
            }

            if (budget.TextureTotalBytes > 0L)
            {
                metrics.Add(FormatBudgetComparison(
                    "Mapped textures",
                    textureBytes,
                    budget.TextureTotalBytes));
            }

            if (budget.AudioTotalBytes > 0L)
            {
                metrics.Add(FormatBudgetComparison(
                    "Mapped audio",
                    audioBytes,
                    budget.AudioTotalBytes));
            }

            if (budget.SingleAssetBytes > 0L)
            {
                metrics.Add(FormatBudgetComparison(
                    "Largest packed asset",
                    largestAssetBytes,
                    budget.SingleAssetBytes));
            }

            return "Measured status: " + string.Join(" · ", metrics);
        }

        private static string FormatBudgetComparison(
            string label,
            long measuredBytes,
            long budgetBytes)
        {
            return $"{label} {FormatBytes(measuredBytes)} / " +
                   $"{FormatBytes(budgetBytes)} " +
                   $"({(measuredBytes > budgetBytes ? "Over" : "Pass")})";
        }

        private static long AddSizeBytes(long left, long right)
        {
            long safeRight = Math.Max(0L, right);
            return left >= long.MaxValue - safeRight
                ? long.MaxValue
                : left + safeRight;
        }

        private void DrawSizeAssetRows(
            VisualElement parent,
            OptimizationSizeSnapshot size)
        {
            const int maximumRows = 100;
            parent.Clear();
            int displayed = 0;
            int matching = 0;
            string filter = (_sizeSearchText ?? string.Empty).Trim();
            for (int index = 0; index < size.Assets.Count; index++)
            {
                OptimizationSizeSnapshot.AssetEntry entry =
                    size.Assets[index];
                if (!string.IsNullOrEmpty(filter) &&
                    entry.AssetPath.IndexOf(
                        filter,
                        StringComparison.OrdinalIgnoreCase) < 0)
                {
                    continue;
                }

                matching++;
                if (displayed >= maximumRows)
                {
                    continue;
                }

                var row = new VisualElement();
                row.AddToClassList("finding-row");
                Label title = new Label(entry.AssetPath);
                title.AddToClassList("finding-title");
                row.Add(title);
                row.Add(new Label(
                    "Packed (pre-compression): " +
                    (entry.HasPackedMeasurement
                        ? FormatBytes(entry.PackedBytes) + " (Measured)"
                        : "Unavailable") +
                    " · Editor native: " +
                    (entry.NativeMemoryBytes > 0L
                        ? FormatBytes(entry.NativeMemoryBytes) +
                          " (Measured)"
                        : "Unavailable") +
                    " · Texture payload: " +
                    (entry.EstimatedImportedBytes > 0L
                        ? FormatBytes(entry.EstimatedImportedBytes) +
                          " (Estimated)"
                        : "Unavailable") +
                    " · Source: " +
                    (entry.SourceBytes > 0L
                        ? FormatBytes(entry.SourceBytes) + " (Calculated)"
                        : "Unavailable")));
                var actions = new VisualElement();
                actions.AddToClassList("finding-actions");
                actions.Add(new Button(() => SelectAsset(entry.AssetPath))
                {
                    text = "Select Asset"
                });
                row.Add(actions);
                parent.Add(row);
                displayed++;
            }

            if (matching == 0)
            {
                Label empty = new Label("No cached assets match the filter.");
                empty.AddToClassList("empty-state");
                parent.Add(empty);
            }
            else if (matching > maximumRows)
            {
                Label capped = new Label(
                    $"Showing the top {maximumRows} of {matching} cached " +
                    "assets. Refine the filter to narrow the list.");
                capped.AddToClassList("muted-label");
                parent.Add(capped);
            }
        }

        private void DrawAnalysis()
        {
            AddPageTitle("Analysis");
            if (_analysis == null)
            {
                AddEmpty("Analyze Project to create a current finding list.");
                return;
            }

            _content.Add(new HelpBox(
                "Policy Changes align managed default fields with the config; they do not imply savings. " +
                "Optimization Findings highlight costs to review, including on assets already matching policy. " +
                "They do not add automatic changes. Measure the outcome on your target platform.",
                HelpBoxMessageType.Info));
            _findingPage = DrawPagination(_analysis.Findings.Count, _findingPage,
                page => { _findingPage = page; DrawPage(); });
            for (int index = _findingPage * RowsPerPage;
                 index < Math.Min(_analysis.Findings.Count, (_findingPage + 1) * RowsPerPage); index++)
            {
                AddFinding(_analysis.Findings[index]);
            }

            if (_analysis.Findings.Count == 0)
            {
                AddEmpty("No findings for the selected config and rules.");
            }
        }

        private void DrawPlan()
        {
            AddPageTitle("Optimization Plan");
            if (_plan == null || _plan.Changes.Count == 0)
            {
                AddEmpty("Analyze Project to build a change plan.");
                return;
            }

            _content.Add(new HelpBox(
                "Safe changes use Apply Safe Changes. For Review Required " +
                "items, select only the individual field differences you " +
                "reviewed, then use Apply Approved. Manual Action items " +
                "remain manual. Override Sample Rate policy and Hz are one " +
                "paired decision.",
                HelpBoxMessageType.Info));

            VisualElement selectionActions = new VisualElement();
            selectionActions.AddToClassList("finding-actions");
            Button selectAll = new Button(() => SetAllReviewChangesApproved(true))
            {
                text = "Select All",
                tooltip = "Select every Review Required change across all pages. Does not apply changes."
            };
            selectAll.SetEnabled(!IsEditorBusy() && !_isSnapshotStale);
            selectionActions.Add(selectAll);
            Button clearSelection = new Button(() => SetAllReviewChangesApproved(false))
            {
                text = "Clear Selection"
            };
            clearSelection.SetEnabled(!IsEditorBusy() && _approvedReviewChangeKeys.Count > 0);
            selectionActions.Add(clearSelection);
            selectionActions.Add(new Label($"{_approvedReviewChangeKeys.Count} selected across all pages"));
            _content.Add(selectionActions);

            _planPage = DrawPagination(_plan.Changes.Count, _planPage,
                page => { _planPage = page; DrawPage(); });
            for (int index = _planPage * RowsPerPage;
                 index < Math.Min(_plan.Changes.Count, (_planPage + 1) * RowsPerPage); index++)
            {
                AddPlanChange(_plan.Changes[index]);
            }
        }

        private int DrawPagination(int count, int page, Action<int> select)
        {
            int lastPage = Math.Max(0, (count - 1) / RowsPerPage);
            page = Math.Max(0, Math.Min(page, lastPage));
            int selected = page;
            VisualElement navigation = new VisualElement();
            navigation.AddToClassList("finding-actions");
            Button previous = new Button(() => select(selected - 1)) { text = "Previous" };
            previous.SetEnabled(page > 0);
            navigation.Add(previous);
            navigation.Add(new Label($"Page {page + 1}/{lastPage + 1} · {count} items"));
            Button next = new Button(() => select(selected + 1)) { text = "Next" };
            next.SetEnabled(page < lastPage);
            navigation.Add(next);
            _content.Add(navigation);
            return page;
        }

        private void DrawProfiles()
        {
            AddPageTitle("Profiles & Rules");
            if (_config == null)
            {
                AddEmpty("Create or select a project config first.");
                return;
            }

            var help = new HelpBox(
                "Profiles are editable project data. Automatic import uses " +
                "the most specific matching path rule, then the default " +
                "profile. Exclusions take precedence. Size budget values " +
                "are MB (1,048,576 bytes); zero disables that limit. " +
                "Texture, audio, and single-asset limits use measured " +
                "pre-compression packed contribution.",
                HelpBoxMessageType.Info);
            _content.Add(help);
            _content.Add(new HelpBox(
                "Import Mode: " + _config.ImportMode + ". Checked Managed Fields = Set Value; " +
                "unchecked = Keep Existing. New Assets Only applies when no import settings/meta exist. " +
                "Enforce Policy reapplies managed fields on reimport. Analyze previews existing assets " +
                "without changing them; Apply Approved creates a restore point. Platform overrides stay unchanged. " +
                "Load Type is an explicit per-profile choice; use path rules for music versus short effects.",
                HelpBoxMessageType.Info));

            _content.Add(new HelpBox(
                "Enforce Policy can reimport existing matching assets when this config is saved, " +
                "and overwrite their managed default fields. Automatic imports do not create restore history. " +
                "Use version control for recovery. For a preview and restore point, keep Import Mode Disabled, " +
                "save the config, Analyze, then Apply Approved. New Assets Only preserves existing meta settings.",
                HelpBoxMessageType.Warning));

            OptimizationModels.PlatformDescriptor platform =
                _platformResolver.ResolveActive();
            _config.TryResolveSizeBudget(
                platform,
                out OptimizationSizeSnapshot.Budget activeBudget);
            string budgetStatus = activeBudget.IsConfigured
                ? $"Current target {platform.Id} resolves to " +
                  $"'{activeBudget.ConfiguredPlatformId}' " +
                  $"({(activeBudget.IsExactMatch ? "exact" : "wildcard")})."
                : $"Current target {platform.Id} has no size budget.";
            Label budgetLabel = new Label(budgetStatus);
            budgetLabel.AddToClassList("muted-label");
            _content.Add(budgetLabel);

            if (!_config.HasExactSizeBudget(platform.Id))
            {
                var addBudget = new Button(AddCurrentTargetSizeBudget)
                {
                    text = "Add Current Target Budget"
                };
                addBudget.SetEnabled(
                    platform.IsSupported && !IsEditorBusy());
                _content.Add(addBudget);
            }

            var inspector = new InspectorElement(_config);
            inspector.SetEnabled(!IsEditorBusy());
            inspector.RegisterCallback<SerializedPropertyChangeEvent>(
                _ => InvalidateAnalysisForConfigEdit());
            _content.Add(inspector);
        }

        private void InvalidateAnalysisForConfigEdit()
        {
            if (_analysis == null && _plan == null)
            {
                return;
            }

            _analysis = null;
            _plan = null;
            _approvedReviewChangeKeys.Clear();
            _isSnapshotStale = false;
            SetStatus(
                "Optimization config changed. Save it, then run Analyze " +
                "Project to create a new snapshot.");
            RefreshActions();
        }

        private void AddCurrentTargetSizeBudget()
        {
            if (_config == null || IsEditorBusy())
            {
                return;
            }

            OptimizationModels.PlatformDescriptor platform =
                _platformResolver.ResolveActive();
            if (!platform.IsSupported || string.IsNullOrEmpty(platform.Id))
            {
                SetStatus(
                    "The current target does not expose a supported generic " +
                    "budget ID.");
                return;
            }

            Undo.RecordObject(_config, "Add Optimization Size Budget");
            if (!_config.EnsureSizeBudget(platform.Id))
            {
                SetStatus(
                    "A size budget already exists for the current target.");
                return;
            }

            EditorUtility.SetDirty(_config);
            _analysis = null;
            _plan = null;
            _approvedReviewChangeKeys.Clear();
            _isSnapshotStale = false;
            SetStatus(
                $"Added a disabled size budget for {platform.DisplayName}. " +
                "Set only the limits you need, then save the config before " +
                "analysis.");
            RefreshActions();
            DrawPage();
        }

        private void DrawHistory()
        {
            AddPageTitle("Change History");
            IReadOnlyList<string> restorePoints =
                _restoreService.GetRestorePoints();
            if (restorePoints.Count == 0)
            {
                AddEmpty("No restore points have been created.");
                return;
            }

            for (int index = 0; index < restorePoints.Count; index++)
            {
                string path = restorePoints[index];
                var row = new VisualElement();
                row.AddToClassList("finding-row");
                row.Add(new Label(Path.GetFileNameWithoutExtension(path)));
                Label location = new Label(path);
                location.AddToClassList("finding-meta");
                row.Add(location);

                if (index == 0)
                {
                    var restore = new Button(() => RestoreLatest())
                    {
                        text = "Restore Latest"
                    };
                    restore.SetEnabled(!IsEditorBusy());
                    row.Add(restore);
                }

                _content.Add(row);
            }
        }

        private void RestoreLatest()
        {
            if (IsEditorBusy() || !EditorUtility.DisplayDialog(
                    "Restore Optimization Settings",
                    "Restore importer settings from the latest restore point?",
                    "Restore",
                    "Cancel"))
            {
                return;
            }

            Execute(
                "Restoring import settings...",
                () =>
                {
                    OptimizationModels.OptimizationApplyResult result =
                        _restoreService.RestoreLatestResult();
                    SetStatus(result.Message);
                    if (result.Status ==
                        OptimizationModels.OptimizationApplyStatus.Succeeded)
                    {
                        _analysis = null;
                        _plan = null;
                        _isSnapshotStale = true;
                    }
                });
        }

        private void DrawEvidence()
        {
            AddPageTitle("Evidence");
            IReadOnlyList<OptimizationModels.EvidenceEntry> evidence =
                OptimizationEvidenceCatalog.Create();
            for (int index = 0; index < evidence.Count; index++)
            {
                OptimizationModels.EvidenceEntry entry = evidence[index];
                var row = new VisualElement();
                row.AddToClassList("finding-row");
                row.Add(new Label(entry.Title));
                Label meta = new Label(
                    $"{entry.Applicability} · Reviewed {entry.VerifiedDate}");
                meta.AddToClassList("finding-meta");
                row.Add(meta);
                row.Add(new Button(
                    () => Application.OpenURL(entry.DocumentationUrl))
                {
                    text = "Open Documentation"
                });
                _content.Add(row);
            }
        }

        private void AddPlanChange(
            OptimizationModels.OptimizationPlanChange change)
        {
            var row = new VisualElement();
            row.AddToClassList("finding-row");
            row.AddToClassList(
                change.Safety == OptimizationModels.ChangeSafety.Safe
                    ? "safe"
                    : "review");

            Label title = new Label(change.Property.ToString());
            title.AddToClassList("finding-title");
            row.Add(title);
            row.Add(new Label(
                change.ExpectedValue.ToDisplayString(change.Property) +
                " → " +
                change.DesiredValue.ToDisplayString(change.Property)));
            row.Add(new Label(change.Reason));

            Label meta = new Label(
                $"{change.Safety} · {change.Scope} · {change.AssetPath}");
            meta.AddToClassList("finding-meta");
            row.Add(meta);

            var actions = new VisualElement();
            actions.AddToClassList("finding-actions");
            actions.Add(new Button(() => SelectAsset(change.AssetPath))
            {
                text = "Select Asset"
            });
            if (change.Safety ==
                OptimizationModels.ChangeSafety.ReviewRequired)
            {
                var approval = new Toggle("Approved")
                {
                    value = _approvedReviewChangeKeys.Contains(
                        change.SelectionKey)
                };
                approval.SetEnabled(!IsEditorBusy() && !_isSnapshotStale);
                approval.RegisterValueChangedCallback(
                    value => SetReviewChangeApproval(
                        change,
                        value.newValue));
                actions.Add(approval);
            }

            row.Add(actions);
            _content.Add(row);
        }

        private void AddFinding(
            OptimizationModels.OptimizationFinding finding)
        {
            var row = new VisualElement();
            row.AddToClassList("finding-row");
            row.AddToClassList(
                finding.Safety == OptimizationModels.ChangeSafety.Safe
                    ? "safe"
                    : "review");

            string category = finding.RuleId.StartsWith("import.policy.", StringComparison.Ordinal)
                ? "Policy Change" : "Optimization Finding";
            Label title = new Label(category + ": " + finding.Title);
            title.AddToClassList("finding-title");
            row.Add(title);
            row.Add(new Label(finding.Details));
            string sizeText;
            if (finding.RuleId.StartsWith(
                    "size.budget.",
                    StringComparison.Ordinal) &&
                finding.CurrentBytes > finding.EstimatedBytes)
            {
                sizeText = FormatBytes(
                    finding.CurrentBytes - finding.EstimatedBytes) +
                    " over budget";
            }
            else if (finding.AssetKind ==
                     OptimizationModels.AssetKind.Build)
            {
                sizeText = finding.CurrentBytes > 0L
                    ? FormatBytes(finding.CurrentBytes) + " measured"
                    : "No size measurement";
            }
            else
            {
                sizeText = finding.CurrentBytes <= 0L && finding.EstimatedBytes <= 0L
                    ? "Size impact unavailable; reimport and rebuild to measure"
                    : FormatBytes(finding.EstimatedSavingsBytes) +
                           " potential";
            }

            Label meta = new Label(
                $"{finding.Safety} · {finding.EvidenceKind} · " +
                $"{sizeText} · {finding.AssetPath}");
            meta.AddToClassList("finding-meta");
            row.Add(meta);

            if (finding.AssetKind != OptimizationModels.AssetKind.Build)
            {
                var actions = new VisualElement();
                actions.AddToClassList("finding-actions");
                actions.Add(new Button(() => SelectAsset(finding.AssetPath))
                {
                    text = "Select Asset"
                });
                row.Add(actions);
            }

            _content.Add(row);
        }

        private void AddPageTitle(string title)
        {
            Label label = new Label(title);
            label.AddToClassList("page-title");
            _content.Add(label);
        }

        private void AddEmpty(string message)
        {
            Label label = new Label(message);
            label.AddToClassList("empty-state");
            _content.Add(label);
        }

        private static void AddSummaryCard(
            VisualElement parent,
            string value,
            string label)
        {
            var card = new VisualElement();
            card.AddToClassList("summary-card");
            Label valueLabel = new Label(value);
            valueLabel.AddToClassList("summary-value");
            card.Add(valueLabel);
            Label title = new Label(label);
            title.AddToClassList("summary-label");
            card.Add(title);
            parent.Add(card);
        }

        private static void SelectAsset(string path)
        {
            UnityEngine.Object asset =
                AssetDatabase.LoadMainAssetAtPath(path);
            if (asset != null)
            {
                Selection.activeObject = asset;
                EditorGUIUtility.PingObject(asset);
            }
        }

        private void Execute(string status, Action action)
        {
            _isBusy = true;
            SetStatus(status);
            RefreshActions();
            try
            {
                action();
            }
            catch (OperationCanceledException)
            {
                SetStatus("Analysis cancelled. No importer was changed.");
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                SetStatus(exception.Message);
                EditorUtility.DisplayDialog(
                    "Unity Architect Optimizer",
                    exception.Message,
                    "OK");
            }
            finally
            {
                _isBusy = false;
                RefreshActions();
                DrawPage();
            }
        }

        private void ScheduleProjectRefresh()
        {
            if (_refreshScheduled)
            {
                return;
            }

            _refreshScheduled = true;
            EditorApplication.delayCall += RunScheduledProjectRefresh;
        }

        private void RunScheduledProjectRefresh()
        {
            EditorApplication.delayCall -= RunScheduledProjectRefresh;
            _refreshScheduled = false;
            if (this == null)
            {
                return;
            }

            _isSnapshotStale = _analysis != null;
            RefreshEnvironment();
            RefreshActions();
            if (_isSnapshotStale)
            {
                DrawPage();
                SetStatus(
                    "Project assets changed. Run Analyze Project to refresh " +
                    "the snapshot before applying changes.");
            }
        }

        private void OnPlayModeStateChanged(PlayModeStateChange state)
        {
            RefreshActions();
            DrawPage();
        }

        private void RefreshEnvironment()
        {
            OptimizationModels.PlatformDescriptor platform =
                _platformResolver.ResolveActive();
            string environment =
                $"Unity {Application.unityVersion} · {platform.DisplayName}";
            if (_environmentLabel != null)
            {
                _environmentLabel.text = environment;
            }

            if (_footerLabel != null)
            {
                _footerLabel.text =
                    $"Active target: {platform.DisplayName} · Importer key: " +
                    $"{platform.ImporterPlatformName} · " +
                    $"{(platform.IsSupported ? "Supported" : "Unavailable")}";
            }
        }

        private void RefreshActions()
        {
            bool isReady = !IsEditorBusy();
            _analyzeButton?.SetEnabled(_config != null && isReady);
            _applyButton?.SetEnabled(
                _plan != null &&
                _plan.Changes.Count > 0 &&
                CountSafeChanges() > 0 &&
                !_isSnapshotStale &&
                isReady);
            _applyApprovedButton?.SetEnabled(
                _plan != null &&
                _plan.Changes.Count > 0 &&
                CountApprovedReviewChanges() > 0 &&
                !_isSnapshotStale &&
                isReady);
        }

        private void SetStatus(string message)
        {
            if (_statusLabel != null)
            {
                _statusLabel.text = message ?? string.Empty;
            }
        }

        private void ShowLayoutError()
        {
            rootVisualElement.Clear();
            rootVisualElement.Add(new HelpBox(
                "Optimizer layout is incomplete. Reimport the module and " +
                "verify OptimizerWindow.uxml.",
                HelpBoxMessageType.Error));
        }

        private int CountSafeChanges()
        {
            int count = 0;
            if (_plan == null)
            {
                return count;
            }

            for (int index = 0; index < _plan.Changes.Count; index++)
            {
                if (_plan.Changes[index].Safety ==
                    OptimizationModels.ChangeSafety.Safe)
                {
                    count++;
                }
            }

            return count;
        }

        private int CountApprovedReviewChanges()
        {
            int count = 0;
            if (_plan == null)
            {
                return count;
            }

            for (int index = 0; index < _plan.Changes.Count; index++)
            {
                OptimizationModels.OptimizationPlanChange change =
                    _plan.Changes[index];
                if (change.Safety ==
                        OptimizationModels.ChangeSafety.ReviewRequired &&
                    _approvedReviewChangeKeys.Contains(
                        change.SelectionKey))
                {
                    count++;
                }
            }

            return count;
        }

        private void SetAllReviewChangesApproved(bool isApproved)
        {
            if (_plan == null || IsEditorBusy() || (isApproved && _isSnapshotStale))
            {
                return;
            }
            _approvedReviewChangeKeys.Clear();
            if (isApproved)
            {
                foreach (OptimizationModels.OptimizationPlanChange change in _plan.Changes)
                {
                    if (change.Safety == OptimizationModels.ChangeSafety.ReviewRequired)
                    {
                        _approvedReviewChangeKeys.Add(change.SelectionKey);
                    }
                }
            }
            RefreshActions();
            DrawPage();
        }

        private void SetReviewChangeApproval(
            OptimizationModels.OptimizationPlanChange change,
            bool isApproved)
        {
            if (IsEditorBusy() || _isSnapshotStale || _plan == null || change == null || change.Safety !=
                OptimizationModels.ChangeSafety.ReviewRequired)
            {
                return;
            }

            if (isApproved)
            {
                SetReviewChangeApproval(change, true, _plan.Changes);
            }
            else
            {
                SetReviewChangeApproval(change, false, _plan.Changes);
            }

            RefreshActions();
            DrawPage();
        }

        private void SetReviewChangeApproval(
            OptimizationModels.OptimizationPlanChange source,
            bool isApproved,
            IReadOnlyList<OptimizationModels.OptimizationPlanChange> changes)
        {
            for (int index = 0; index < changes.Count; index++)
            {
                OptimizationModels.OptimizationPlanChange candidate =
                    changes[index];
                if (!ArePairedAudioSampleRateChanges(source, candidate) &&
                    candidate != source)
                {
                    continue;
                }

                if (isApproved)
                {
                    _approvedReviewChangeKeys.Add(candidate.SelectionKey);
                }
                else
                {
                    _approvedReviewChangeKeys.Remove(candidate.SelectionKey);
                }
            }
        }

        private static bool ArePairedAudioSampleRateChanges(
            OptimizationModels.OptimizationPlanChange left,
            OptimizationModels.OptimizationPlanChange right)
        {
            if (left == null || right == null || left == right ||
                left.Safety != OptimizationModels.ChangeSafety.ReviewRequired ||
                right.Safety != OptimizationModels.ChangeSafety.ReviewRequired ||
                !string.Equals(
                    left.AssetGuid,
                    right.AssetGuid,
                    StringComparison.OrdinalIgnoreCase) ||
                left.Scope != right.Scope)
            {
                return false;
            }

            return (left.Property == OptimizationModels.ImporterProperty
                        .AudioSampleRateSetting &&
                    right.Property == OptimizationModels.ImporterProperty
                        .AudioSampleRateOverride) ||
                   (left.Property == OptimizationModels.ImporterProperty
                        .AudioSampleRateOverride &&
                    right.Property == OptimizationModels.ImporterProperty
                        .AudioSampleRateSetting);
        }

        private string GetApprovedReviewScopeSummary()
        {
            int defaultCount = 0;
            int overrideCount = 0;
            if (_plan != null)
            {
                for (int index = 0; index < _plan.Changes.Count; index++)
                {
                    OptimizationModels.OptimizationPlanChange change =
                        _plan.Changes[index];
                    if (change.Safety !=
                            OptimizationModels.ChangeSafety.ReviewRequired ||
                        !_approvedReviewChangeKeys.Contains(
                            change.SelectionKey))
                    {
                        continue;
                    }

                    if (change.Scope ==
                        OptimizationModels.ImporterSettingScope.PlatformOverride)
                    {
                        overrideCount++;
                    }
                    else
                    {
                        defaultCount++;
                    }
                }
            }

            string targetName = _plan?.Platform?.DisplayName ?? "target";
            return $"Shared default settings: {defaultCount}; existing " +
                   $"{targetName} override settings: {overrideCount}.";
        }

        private bool IsEditorBusy()
        {
            return _isBusy ||
                   EditorApplication.isPlayingOrWillChangePlaymode ||
                   EditorApplication.isCompiling ||
                   EditorApplication.isUpdating;
        }

        private string GetScriptDirectory()
        {
            MonoScript script = MonoScript.FromScriptableObject(this);
            string path = AssetDatabase.GetAssetPath(script);
            return Path.GetDirectoryName(path)?.Replace('\\', '/') ??
                   string.Empty;
        }

        private static string FormatBytes(long bytes)
        {
            double value = Math.Max(0L, bytes);
            string[] units = { "B", "KB", "MB", "GB" };
            int unit = 0;
            while (value >= 1024d && unit < units.Length - 1)
            {
                value /= 1024d;
                unit++;
            }

            return $"{value:0.##} {units[unit]}";
        }
    }
}
