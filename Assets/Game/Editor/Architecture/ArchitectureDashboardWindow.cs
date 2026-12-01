using System;
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Audio.Editor;
using UnityArchitect.Platforms.Unity.EditorUi;
using UnityArchitect.Platforms.Unity.Scene.Editor;
using UnityArchitect.Platforms.Unity.Save.Editor;

namespace Game.Editor
{
    public sealed class ArchitectureDashboardWindow : EditorWindow
    {
        private readonly List<ArchitectureValidationResult> _results =
            new List<ArchitectureValidationResult>();

        private Vector2 _scroll;
        private int _tab;
        private string _moduleSearch = string.Empty;
        private string _assemblySearch = string.Empty;
        private bool _onlyValidationIssues;

        [MenuItem("Tools/Unity Architect/Architecture Dashboard")]
        public static void Open()
        {
            ArchitectureDashboardWindow window =
                GetWindow<ArchitectureDashboardWindow>();

            window.titleContent = new GUIContent("Architecture");
            window.minSize = EditorUiMetrics.DefaultManagerMinSize;
            window.Show();
        }

        private void OnEnable()
        {
            titleContent = new GUIContent("Architecture");
            minSize = EditorUiMetrics.DefaultManagerMinSize;
        }

        private void OnGUI()
        {
            EditorGUILayout.Space(EditorUiMetrics.OuterPadding);
            EditorUiLayout.DrawPageHeader(
                "Unity Architect Dashboard",
                "Inspect assembly boundaries, validate project composition, " +
                "and open architecture assets from one place.");

            _tab = GUILayout.Toolbar(
                _tab,
                new[] { "Overview", "Modules", "Validation", "Assemblies", "Startup Timing" },
                GUILayout.Height(EditorUiMetrics.ToolbarHeight));

            EditorGUILayout.Space(EditorUiMetrics.SectionSpacing);
            _scroll = EditorGUILayout.BeginScrollView(_scroll);

            switch (_tab)
            {
                case 0:
                    DrawOverview();
                    break;
                case 1:
                    DrawModules();
                    break;
                case 2:
                    DrawValidation();
                    break;
                case 3:
                    DrawAssemblies();
                    break;
                case 4:
                    DrawStartupTiming();
                    break;
            }

            EditorGUILayout.EndScrollView();
        }

        private void DrawOverview()
        {
            DrawSection("Runtime Dependency Direction");
            EditorGUILayout.SelectableLabel(
                "Core  →  Systems  →  Platforms.Unity  →  GameFlow  →  Game",
                EditorStyles.textField,
                GUILayout.Height(EditorUiMetrics.ControlHeight));

            EditorGUILayout.Space(EditorUiMetrics.SectionSpacing);
            DrawSection("Project");
            DrawMetric("Unity", Application.unityVersion);
            DrawMetric("Platform", EditorUserBuildSettings.activeBuildTarget.ToString());
            DrawMetric("Scenes in Build", EditorBuildSettings.scenes.Length.ToString());
            DrawMetric("Runtime Assemblies", CountAssemblies(false).ToString());
            DrawMetric("Editor Assemblies", CountAssemblies(true).ToString());
            DrawMetric(
                "Modules",
                ArchitectureProjectAnalyzer
                    .CollectModules()
                    .Length
                    .ToString());

            EditorGUILayout.Space(EditorUiMetrics.SectionSpacing);
            DrawSection("Architecture Health");
            if (_results.Count == 0)
            {
                EditorGUILayout.HelpBox(
                    "Architecture health has not been checked in this window session.",
                    MessageType.None);
            }
            else
            {
                int failures = 0;
                for (int index = 1; index < _results.Count; index++)
                {
                    if (!_results[index].Success)
                    {
                        failures++;
                    }
                }
                EditorGUILayout.HelpBox(
                    failures == 0
                        ? $"Healthy: {_results.Count - 1} checks passed."
                        : $"Architecture issues: {failures}. Open Validation for details.",
                    failures == 0 ? MessageType.Info : MessageType.Warning);
            }
            if (EditorUiLayout.CompactButton(
                    "Run Health Check", 148f,
                    "Run the existing architecture validation checks."))
            {
                ValidateProject();
                _tab = 2;
            }

            ArchitectureStartupTimingReport startup = ArchitectureStartupTimingMonitor.GetReport();
            if (startup.samples.Count > 0)
            {
                DrawMetric("Last Play timing samples", startup.samples.Count.ToString());
                if (EditorUiLayout.CompactButton(
                        "View Startup Timing", 148f,
                        "Inspect timings captured from existing scene logs."))
                {
                    _tab = 4;
                }
            }

            EditorGUILayout.Space(EditorUiMetrics.SectionSpacing);
            DrawSection("Quick Actions");

            using (new EditorGUILayout.HorizontalScope())
            {
                if (EditorUiLayout.CompactButton(
                        "Packages",
                        104f,
                        "Open Unity Architect Package Setup."))
                {
                    EditorApplication.ExecuteMenuItem(
                        "Tools/Unity Architect/Package Setup");
                }

                if (EditorUiLayout.CompactButton(
                        "Pipeline",
                        104f,
                        "Select the first GameFlow Pipeline asset."))
                {
                    SelectFirstAsset("t:GameFlowPipelineConfig");
                }
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                if (EditorUiLayout.CompactButton(
                        "Scene Asset",
                        104f,
                        "Select the first Scene Catalog asset."))
                {
                    SelectFirstAsset("t:SceneCatalog");
                }

                if (EditorUiLayout.CompactButton(
                        "Scene Manager",
                        104f,
                        "Open Scene Catalog Manager."))
                {
                    SceneCatalogWindow.Open();
                }
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                if (EditorUiLayout.CompactButton(
                        "Debug Config",
                        104f,
                        "Select the first Diagnostics UI configuration."))
                {
                    SelectFirstAsset("t:DiagnosticsUiConfig");
                }

                if (EditorUiLayout.CompactButton(
                        "Log Config",
                        104f,
                        "Select the first Log configuration."))
                {
                    SelectFirstAsset("t:LogConfig");
                }
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                if (EditorUiLayout.CompactButton(
                        "Save",
                        104f,
                        "Open Save Manager."))
                {
                    SaveManagerWindow.Open();
                }

                if (EditorUiLayout.CompactButton(
                        "Settings",
                        104f,
                        "Open Settings Manager."))
                {
                    SettingsManagerWindow.Open();
                }
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                if (EditorUiLayout.CompactButton(
                        "Audio",
                        104f,
                        "Open Audio Manager."))
                {
                    AudioManagerWindow.Open();
                }

                if (EditorUiLayout.CompactButton(
                        "Addressables",
                        104f,
                        "Open Addressables Groups."))
                {
                    EditorApplication.ExecuteMenuItem(
                        "Window/Asset Management/Addressables/Groups");
                }
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                if (EditorUiLayout.CompactButton(
                        "Localization",
                        104f,
                        "Select the first Localization configuration."))
                {
                    SelectFirstAsset("t:LocalizationConfig");
                }

                if (EditorUiLayout.CompactButton(
                        "Persistent",
                        104f,
                        "Select the Persistent services scene."))
                {
                    Selection.activeObject = AssetDatabase.LoadMainAssetAtPath(
                        "Assets/Game/Scenes/Application/Persistent.unity");
                }
            }
        }

        private void DrawModules()
        {
            DrawSection("Discovered Modules");
            EditorGUILayout.HelpBox(
                "Modules are discovered from compiled assemblies. Systems modules must stay engine-independent; Unity adapters belong to Platforms.Unity.",
                MessageType.None);

            DrawSearchField(ref _moduleSearch, "Filter by type, namespace, layer or assembly");

            ArchitectureModuleInfo[] modules =
                ArchitectureProjectAnalyzer.CollectModules();

            for (int index = 0; index < modules.Length; index++)
            {
                ArchitectureModuleInfo module = modules[index];
                if (!MatchesSearch(
                        _moduleSearch,
                        module.DisplayName,
                        module.TypeName,
                        module.Layer,
                        module.Assembly))
                {
                    continue;
                }

                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    EditorGUILayout.LabelField(
                        module.DisplayName,
                        EditorStyles.boldLabel);
                    DrawMetric("Layer", module.Layer);
                    DrawMetric("Assembly", module.Assembly);
                    DrawMetric(
                        "Dependencies",
                        module.DependencyStatus);
                    EditorGUILayout.SelectableLabel(
                        module.TypeName,
                        EditorStyles.miniLabel,
                        GUILayout.Height(18f));
                }
            }
        }

        private void DrawValidation()
        {
            DrawSection("Project Validation");

            using (new EditorGUILayout.HorizontalScope())
            {
                if (EditorUiLayout.CompactButton(
                        "Validate",
                        72f,
                        "Validate the project architecture."))
                {
                    ValidateProject();
                }

                if (EditorUiLayout.CompactButton(
                        "Export",
                        72f,
                        "Export the architecture manifest."))
                {
                    ExportManifest();
                }

                if (EditorUiLayout.CompactButton(
                        "Clear",
                        72f,
                        "Clear validation results."))
                {
                    _results.Clear();
                }

                GUI.enabled = _results.Count > 0;
                if (EditorUiLayout.CompactButton(
                        "Copy",
                        72f,
                        "Copy the validation report."))
                {
                    CopyValidationReport();
                }
                GUI.enabled = true;
            }

            _onlyValidationIssues = EditorGUILayout.ToggleLeft(
                "Show issues only",
                _onlyValidationIssues);

            EditorGUILayout.Space(8f);

            if (_results.Count == 0)
            {
                EditorGUILayout.HelpBox(
                    "Run validation to check ScriptableObject configs, scene build settings, and assembly references.",
                    MessageType.None);
                return;
            }

            for (int index = 0; index < _results.Count; index++)
            {
                ArchitectureValidationResult result = _results[index];
                if (_onlyValidationIssues && result.Success)
                {
                    continue;
                }

                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    EditorGUILayout.LabelField(
                        result.Title,
                        result.Success
                            ? EditorStyles.boldLabel
                            : EditorStyles.whiteBoldLabel);
                    EditorGUILayout.LabelField(result.Message, EditorStyles.wordWrappedLabel);

                    if (!string.IsNullOrEmpty(result.AssetPath) &&
                        EditorUiLayout.CompactButton("Select Asset", 96f))
                    {
                        Selection.activeObject =
                            AssetDatabase.LoadMainAssetAtPath(result.AssetPath);
                    }
                }
            }
        }

        private void DrawStartupTiming()
        {
            DrawSection("Editor Startup Timing");
            EditorGUILayout.HelpBox(
                "Captures existing SceneTiming and SplashTiming logs during Editor Play Mode. " +
                "Only recognized successful operation logs are included; missing logs are not zero-duration measurements. " +
                "Operation durations may overlap and must not be summed as total startup time. " +
                "The latest Editor Play session retains up to 150 samples.",
                MessageType.None);

            ArchitectureStartupTimingReport report = ArchitectureStartupTimingMonitor.GetReport();
            using (new EditorGUILayout.HorizontalScope())
            {
                if (EditorUiLayout.CompactButton("Copy Report", 104f,
                        "Copy the captured startup measurements."))
                {
                    EditorGUIUtility.systemCopyBuffer = ArchitectureStartupTimingMonitor.BuildReport();
                    ShowNotification(new GUIContent("Startup timing report copied"));
                }
                if (EditorUiLayout.CompactButton("Clear Timing", 104f,
                        "Remove the latest Editor timing samples."))
                {
                    ArchitectureStartupTimingMonitor.Clear();
                    report = ArchitectureStartupTimingMonitor.GetReport();
                }
            }

            if (report.samples.Count == 0)
            {
                EditorGUILayout.HelpBox(
                    "No recognized successful timing samples have been captured. Run the application in Play Mode with timing logging enabled.",
                    MessageType.Info);
                return;
            }

            DrawMetric("Started (UTC)", report.startedAtUtc);
            DrawMetric("Build Target", report.buildTarget);
            DrawMetric("Captured Operations", report.samples.Count.ToString());

            Dictionary<string, int> counts = new Dictionary<string, int>();
            Dictionary<string, int> slowest = new Dictionary<string, int>();
            foreach (ArchitectureStartupTimingSample sample in report.samples)
            {
                counts.TryGetValue(sample.category, out int count);
                counts[sample.category] = count + 1;
                slowest.TryGetValue(sample.category, out int maximum);
                slowest[sample.category] = Math.Max(maximum, sample.milliseconds);
            }

            EditorGUILayout.Space(EditorUiMetrics.SectionSpacing);
            DrawSection("Timing Summary");
            List<string> categories = new List<string>(counts.Keys);
            categories.Sort(StringComparer.Ordinal);
            foreach (string category in categories)
            {
                DrawMetric(category, $"{counts[category]} operation(s); slowest {slowest[category]} ms");
            }

            EditorGUILayout.Space(EditorUiMetrics.SectionSpacing);
            DrawSection("Captured Operations");
            for (int index = report.samples.Count - 1; index >= 0; index--)
            {
                ArchitectureStartupTimingSample sample = report.samples[index];
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    EditorGUILayout.LabelField(
                        sample.category + " · " + sample.name,
                        EditorStyles.boldLabel);
                    DrawMetric("Duration", sample.milliseconds + " ms");
                    if (sample.category == "Scene Root")
                    {
                        DrawMetric("Service Providers", sample.providerMilliseconds + " ms");
                    }
                }
            }
        }

        private void DrawAssemblies()
        {
            DrawSection("Assembly Boundaries");
            DrawSearchField(ref _assemblySearch, "Filter assembly or reference");

            ArchitectureAssemblyInfo[] assemblies =
                ArchitectureProjectAnalyzer.CollectAssemblies();

            for (int index = 0; index < assemblies.Length; index++)
            {
                ArchitectureAssemblyInfo assembly = assemblies[index];

                bool matches = MatchesSearch(
                    _assemblySearch,
                    assembly.Name);
                for (int referenceIndex = 0;
                     !matches &&
                     referenceIndex < assembly.References.Count;
                     referenceIndex++)
                {
                    matches = MatchesSearch(
                        _assemblySearch,
                        assembly.References[referenceIndex]);
                }

                if (!matches)
                {
                    continue;
                }

                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    EditorGUILayout.LabelField(
                        assembly.Name,
                        EditorStyles.boldLabel);
                    DrawMetric(
                        "Sources",
                        assembly.SourceCount.ToString());
                    DrawMetric(
                        "References",
                        assembly.References.Count.ToString());

                    for (int referenceIndex = 0;
                         referenceIndex < assembly.References.Count;
                         referenceIndex++)
                    {
                        EditorGUILayout.LabelField(
                            "  → " + assembly.References[referenceIndex],
                            EditorStyles.miniLabel);
                    }
                }
            }
        }

        private void ValidateProject()
        {
            _results.Clear();
            _results.AddRange(
                ArchitectureProjectAnalyzer.ValidateProject());
        }

        private void ExportManifest()
        {
            ArchitectureManifest manifest =
                ArchitectureManifestExporter.Export();

            ShowNotification(
                new GUIContent(
                    "Manifest exported · " +
                    manifest.ProjectFingerprint.Substring(0, 8)));
        }

        private static int CountAssemblies(bool editorOnly)
        {
            ArchitectureAssemblyInfo[] assemblies =
                ArchitectureProjectAnalyzer.CollectAssemblies();
            int count = 0;

            for (int index = 0; index < assemblies.Length; index++)
            {
                if (assemblies[index].EditorOnly == editorOnly)
                {
                    count++;
                }
            }

            return count;
        }

        private static void SelectFirstAsset(string filter)
        {
            string[] guids = AssetDatabase.FindAssets(filter);
            if (guids.Length == 0) return;

            Selection.activeObject =
                AssetDatabase.LoadMainAssetAtPath(
                    AssetDatabase.GUIDToAssetPath(guids[0]));
        }

        private static void DrawSection(string title)
        {
            EditorUiLayout.DrawSectionHeader(title);
        }

        private static void DrawMetric(string label, string value)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField(label, GUILayout.Width(180f));
                EditorGUILayout.SelectableLabel(
                    value,
                    GUILayout.Height(EditorUiMetrics.ControlHeight));
            }
        }

        private static void DrawSearchField(
            ref string value,
            string placeholder)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                value = EditorGUILayout.TextField(
                    GUIContent.none,
                    value ?? string.Empty,
                    EditorStyles.toolbarSearchField,
                    GUILayout.Height(EditorUiMetrics.ToolbarHeight));

                if (string.IsNullOrEmpty(value))
                {
                    Rect rect = GUILayoutUtility.GetLastRect();
                    rect.x += 18f;
                    EditorGUI.LabelField(
                        rect,
                        placeholder,
                        EditorStyles.miniLabel);
                }

                if (GUILayout.Button(
                        "Clear",
                        EditorStyles.toolbarButton,
                        GUILayout.Width(52f),
                        GUILayout.Height(EditorUiMetrics.ToolbarHeight)))
                {
                    value = string.Empty;
                    GUI.FocusControl(null);
                }
            }

            EditorGUILayout.Space(EditorUiMetrics.SectionSpacing);
        }

        private static bool MatchesSearch(
            string query,
            params string[] values)
        {
            if (string.IsNullOrWhiteSpace(query))
            {
                return true;
            }

            string trimmed = query.Trim();
            for (int index = 0; index < values.Length; index++)
            {
                if (!string.IsNullOrEmpty(values[index]) &&
                    values[index].IndexOf(
                        trimmed,
                        StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return true;
                }
            }

            return false;
        }

        private void CopyValidationReport()
        {
            StringBuilder builder = new StringBuilder(1024);
            builder.AppendLine("Unity Architect Validation");
            builder.AppendLine(DateTime.Now.ToString("O"));

            for (int index = 0; index < _results.Count; index++)
            {
                ArchitectureValidationResult result = _results[index];
                builder.Append(result.Success ? "[OK] " : "[ISSUE] ");
                builder.Append(result.Title);
                builder.Append(": ");
                builder.AppendLine(result.Message);

                if (!string.IsNullOrEmpty(result.AssetPath))
                {
                    builder.AppendLine("  " + result.AssetPath);
                }
            }

            EditorGUIUtility.systemCopyBuffer = builder.ToString();
            ShowNotification(new GUIContent("Validation report copied"));
        }

    }
}
