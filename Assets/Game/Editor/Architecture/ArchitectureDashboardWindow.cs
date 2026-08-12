using System;
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Audio.Editor;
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
            window.minSize = new Vector2(680f, 440f);
            window.Show();
        }

        private void OnEnable()
        {
            titleContent = new GUIContent("Architecture");
            minSize = new Vector2(680f, 440f);
        }

        private void OnGUI()
        {
            EditorGUILayout.Space(8f);
            EditorGUILayout.LabelField(
                "Unity Architect Dashboard",
                EditorStyles.boldLabel);

            EditorGUILayout.HelpBox(
                "Inspect assembly boundaries, validate project composition, " +
                "and open architecture assets from one place.",
                MessageType.Info);

            _tab = GUILayout.Toolbar(
                _tab,
                new[] { "Overview", "Modules", "Validation", "Assemblies" },
                GUILayout.Height(30f));

            EditorGUILayout.Space(8f);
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
            }

            EditorGUILayout.EndScrollView();
        }

        private static void DrawOverview()
        {
            DrawSection("Runtime Dependency Direction");
            EditorGUILayout.SelectableLabel(
                "Core  →  Systems  →  Platforms.Unity  →  GameFlow  →  Game",
                EditorStyles.textField,
                GUILayout.Height(22f));

            EditorGUILayout.Space(8f);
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

            EditorGUILayout.Space(8f);
            DrawSection("Quick Actions");

            if (GUILayout.Button("Open Package Setup", GUILayout.Height(30f)))
            {
                EditorApplication.ExecuteMenuItem(
                    "Tools/Unity Architect/Package Setup");
            }

            if (GUILayout.Button("Select GameFlow Pipeline", GUILayout.Height(30f)))
            {
                SelectFirstAsset("t:GameFlowPipelineConfig");
            }

            if (GUILayout.Button("Select Scene Catalog", GUILayout.Height(30f)))
            {
                SelectFirstAsset("t:SceneCatalog");
            }

            if (GUILayout.Button("Open Scene Catalog", GUILayout.Height(30f)))
            {
                SceneCatalogWindow.Open();
            }

            if (GUILayout.Button("Select Runtime Debug Config", GUILayout.Height(30f)))
            {
                SelectFirstAsset("t:RuntimeDebugConfig");
            }

            if (GUILayout.Button("Select Log Config", GUILayout.Height(30f)))
            {
                SelectFirstAsset("t:LogConfig");
            }

            if (GUILayout.Button("Open Save Manager", GUILayout.Height(30f)))
            {
                SaveManagerWindow.Open();
            }

            if (GUILayout.Button("Open Settings Manager", GUILayout.Height(30f)))
            {
                SettingsManagerWindow.Open();
            }

            if (GUILayout.Button("Open Audio Manager", GUILayout.Height(30f)))
            {
                AudioManagerWindow.Open();
            }

            if (GUILayout.Button("Open Addressables Groups", GUILayout.Height(30f)))
            {
                EditorApplication.ExecuteMenuItem(
                    "Window/Asset Management/Addressables/Groups");
            }

            if (GUILayout.Button("Select Localization Config", GUILayout.Height(30f)))
            {
                SelectFirstAsset("t:LocalizationConfig");
            }

            if (GUILayout.Button("Select Feature Flags Config", GUILayout.Height(30f)))
            {
                SelectFirstAsset("t:FeatureFlagConfig");
            }

            if (GUILayout.Button("Select Persistent Services Scene", GUILayout.Height(30f)))
            {
                Selection.activeObject = AssetDatabase.LoadMainAssetAtPath(
                    "Assets/Scenes/Persistent.unity");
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
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Validate Project", GUILayout.Height(34f)))
                {
                    ValidateProject();
                }

                if (GUILayout.Button(
                        "Export Manifest",
                        GUILayout.Width(130f),
                        GUILayout.Height(34f)))
                {
                    ExportManifest();
                }

                if (GUILayout.Button("Clear", GUILayout.Width(100f), GUILayout.Height(34f)))
                {
                    _results.Clear();
                }

                GUI.enabled = _results.Count > 0;
                if (GUILayout.Button("Copy Report", GUILayout.Width(120f), GUILayout.Height(34f)))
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
                        GUILayout.Button("Select Asset", GUILayout.Width(110f)))
                    {
                        Selection.activeObject =
                            AssetDatabase.LoadMainAssetAtPath(result.AssetPath);
                    }
                }
            }
        }

        private void DrawAssemblies()
        {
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
            EditorGUILayout.LabelField(title, EditorStyles.boldLabel);
        }

        private static void DrawMetric(string label, string value)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField(label, GUILayout.Width(180f));
                EditorGUILayout.SelectableLabel(value, GUILayout.Height(18f));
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
                    GUILayout.Height(24f));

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
                        GUILayout.Height(24f)))
                {
                    value = string.Empty;
                    GUI.FocusControl(null);
                }
            }

            EditorGUILayout.Space(6f);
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
