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

            _analyzeButton.clicked += AnalyzeProject;
            _applyButton.clicked += ApplySafeChanges;
            _applyApprovedButton.clicked += ApplyApprovedReviewChanges;
            rootVisualElement.Q<Button>("create-config-button").clicked +=
                CreateConfig;
            rootVisualElement.Q<Button>("select-config-button").clicked +=
                SelectConfig;

            BindTab(Page.Overview, "overview-tab");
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
                    _analysis = _auditService.Analyze(_config);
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
            _content.Add(cards);

            Label captured = new Label(
                $"Snapshot: {_analysis.Snapshot.CapturedAtUtc:u} · " +
                $"{_analysis.Snapshot.UnityVersion} · " +
                $"{_analysis.Snapshot.Platform.DisplayName}");
            captured.AddToClassList("muted-label");
            _content.Add(captured);
            DrawEvidence();
        }

        private void DrawAnalysis()
        {
            AddPageTitle("Analysis");
            if (_analysis == null)
            {
                AddEmpty("Analyze Project to create a current finding list.");
                return;
            }

            for (int index = 0; index < _analysis.Findings.Count; index++)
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

            for (int index = 0; index < _plan.Changes.Count; index++)
            {
                AddPlanChange(_plan.Changes[index]);
            }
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
                "profile. Exclusions take precedence.",
                HelpBoxMessageType.Info);
            _content.Add(help);
            _content.Add(new InspectorElement(_config));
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

            Label title = new Label(finding.Title);
            title.AddToClassList("finding-title");
            row.Add(title);
            row.Add(new Label(finding.Details));
            Label meta = new Label(
                $"{finding.Safety} · {finding.EvidenceKind} · " +
                $"{FormatBytes(finding.EstimatedSavingsBytes)} potential · " +
                finding.AssetPath);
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

        private void SetReviewChangeApproval(
            OptimizationModels.OptimizationPlanChange change,
            bool isApproved)
        {
            if (_plan == null || change == null || change.Safety !=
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
