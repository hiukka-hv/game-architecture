using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Compilation;
using UnityEngine;

namespace Game.Editor
{
    public sealed class ArchitectureDashboardWindow : EditorWindow
    {
        private readonly List<ValidationResult> _results =
            new List<ValidationResult>();

        private Vector2 _scroll;
        private int _tab;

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
                new[] { "Overview", "Validation", "Assemblies" },
                GUILayout.Height(30f));

            EditorGUILayout.Space(8f);
            _scroll = EditorGUILayout.BeginScrollView(_scroll);

            switch (_tab)
            {
                case 0:
                    DrawOverview();
                    break;
                case 1:
                    DrawValidation();
                    break;
                case 2:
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

            EditorGUILayout.Space(8f);
            DrawSection("Quick Actions");

            if (GUILayout.Button("Select GameFlow Pipeline", GUILayout.Height(30f)))
            {
                SelectFirstAsset("t:GameFlowPipelineConfig");
            }

            if (GUILayout.Button("Select Scene Catalog", GUILayout.Height(30f)))
            {
                SelectFirstAsset("t:SceneCatalog");
            }

            if (GUILayout.Button("Select Runtime Debug Config", GUILayout.Height(30f)))
            {
                SelectFirstAsset("t:RuntimeDebugConfig");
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

                if (GUILayout.Button("Clear", GUILayout.Width(100f), GUILayout.Height(34f)))
                {
                    _results.Clear();
                }
            }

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
                ValidationResult result = _results[index];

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

        private static void DrawAssemblies()
        {
            Assembly[] assemblies = CompilationPipeline.GetAssemblies();
            Array.Sort(
                assemblies,
                (left, right) => string.Compare(
                    left.name,
                    right.name,
                    StringComparison.Ordinal));

            for (int index = 0; index < assemblies.Length; index++)
            {
                Assembly assembly = assemblies[index];

                if (!assembly.name.StartsWith("UnityArchitect.", StringComparison.Ordinal))
                {
                    continue;
                }

                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    EditorGUILayout.LabelField(assembly.name, EditorStyles.boldLabel);
                    DrawMetric("Sources", assembly.sourceFiles.Length.ToString());
                    DrawMetric("References", assembly.assemblyReferences.Length.ToString());

                    for (int referenceIndex = 0;
                         referenceIndex < assembly.assemblyReferences.Length;
                         referenceIndex++)
                    {
                        EditorGUILayout.LabelField(
                            "  → " + assembly.assemblyReferences[referenceIndex].name,
                            EditorStyles.miniLabel);
                    }
                }
            }
        }

        private void ValidateProject()
        {
            _results.Clear();

            ValidateAllAssetsWithMethod("Validate");
            ValidateBuildScenes();
            ValidateAssemblyDefinitions();

            int failures = 0;
            for (int index = 0; index < _results.Count; index++)
            {
                if (!_results[index].Success) failures++;
            }

            _results.Insert(
                0,
                new ValidationResult(
                    failures == 0,
                    "Summary",
                    failures == 0
                        ? $"Validation passed ({_results.Count} checks)."
                        : $"Validation found {failures} issue(s).",
                    null));
        }

        private void ValidateAllAssetsWithMethod(string methodName)
        {
            string[] guids = AssetDatabase.FindAssets("t:ScriptableObject", new[] { "Assets/Game/Configs" });

            for (int index = 0; index < guids.Length; index++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[index]);
                ScriptableObject asset = AssetDatabase.LoadAssetAtPath<ScriptableObject>(path);

                if (asset == null) continue;

                var method = asset.GetType().GetMethod(
                    methodName,
                    Type.EmptyTypes);

                if (method == null) continue;

                try
                {
                    method.Invoke(asset, null);
                    _results.Add(new ValidationResult(true, asset.name, "Valid", path));
                }
                catch (Exception exception)
                {
                    Exception cause = exception.InnerException ?? exception;
                    _results.Add(new ValidationResult(false, asset.name, cause.Message, path));
                }
            }
        }

        private void ValidateBuildScenes()
        {
            EditorBuildSettingsScene[] scenes = EditorBuildSettings.scenes;

            if (scenes.Length == 0)
            {
                _results.Add(new ValidationResult(false, "Build Scenes", "No scenes are configured.", null));
                return;
            }

            bool bootstrapFirst =
                scenes[0].enabled &&
                Path.GetFileNameWithoutExtension(scenes[0].path) == "Bootstrap";

            _results.Add(
                new ValidationResult(
                    bootstrapFirst,
                    "Bootstrap Scene",
                    bootstrapFirst
                        ? "Bootstrap is the first enabled build scene."
                        : "Bootstrap must be the first enabled build scene.",
                    bootstrapFirst ? scenes[0].path : null));
        }

        private void ValidateAssemblyDefinitions()
        {
            string[] guids = AssetDatabase.FindAssets("t:AssemblyDefinitionAsset", new[] { "Assets/UnityArchitect", "Assets/Game" });

            for (int index = 0; index < guids.Length; index++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[index]);

                try
                {
                    string json = File.ReadAllText(path);
                    JsonUtility.FromJson<AssemblyDefinitionProbe>(json);
                    _results.Add(new ValidationResult(true, Path.GetFileName(path), "JSON valid", path));
                }
                catch (Exception exception)
                {
                    _results.Add(new ValidationResult(false, Path.GetFileName(path), exception.Message, path));
                }
            }
        }

        private static int CountAssemblies(bool editorOnly)
        {
            Assembly[] assemblies = CompilationPipeline.GetAssemblies();
            int count = 0;

            for (int index = 0; index < assemblies.Length; index++)
            {
                if (!assemblies[index].name.StartsWith("UnityArchitect.", StringComparison.Ordinal)) continue;

                bool isEditor =
                    (assemblies[index].flags & AssemblyFlags.EditorAssembly) != 0;

                if (isEditor == editorOnly) count++;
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

        [Serializable]
        private sealed class AssemblyDefinitionProbe
        {
            public string name;
        }

        private sealed class ValidationResult
        {
            public bool Success { get; }
            public string Title { get; }
            public string Message { get; }
            public string AssetPath { get; }

            public ValidationResult(
                bool success,
                string title,
                string message,
                string assetPath)
            {
                Success = success;
                Title = title;
                Message = message;
                AssetPath = assetPath;
            }
        }
    }
}
