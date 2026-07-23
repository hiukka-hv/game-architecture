using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.Compilation;
using UnityEngine;
using UnityArchitect.Core.Modules;

namespace Game.Editor
{
    public sealed class ArchitectureDashboardWindow : EditorWindow
    {
        private readonly List<ValidationResult> _results =
            new List<ValidationResult>();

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
            DrawMetric("Modules", TypeCache.GetTypesDerivedFrom<IModule>().Count.ToString());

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

            if (GUILayout.Button("Select Transition Config", GUILayout.Height(30f)))
            {
                SelectFirstAsset("t:TransitionConfig");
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

            List<Type> moduleTypes =
                new List<Type>(TypeCache.GetTypesDerivedFrom<IModule>());

            moduleTypes.Sort(
                (left, right) => string.Compare(
                    left.FullName,
                    right.FullName,
                    StringComparison.Ordinal));

            for (int index = 0; index < moduleTypes.Count; index++)
            {
                Type moduleType = moduleTypes[index];

                if (moduleType.IsAbstract || moduleType.IsInterface)
                {
                    continue;
                }

                string layer = GetModuleLayer(moduleType);
                string assemblyName = moduleType.Assembly.GetName().Name;
                if (!MatchesSearch(
                        _moduleSearch,
                        moduleType.Name,
                        moduleType.FullName,
                        layer,
                        assemblyName))
                {
                    continue;
                }

                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    EditorGUILayout.LabelField(moduleType.Name, EditorStyles.boldLabel);
                    DrawMetric("Layer", layer);
                    DrawMetric("Assembly", assemblyName);
                    EditorGUILayout.SelectableLabel(
                        moduleType.FullName,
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
                ValidationResult result = _results[index];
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

                bool matches = MatchesSearch(_assemblySearch, assembly.name);
                for (int referenceIndex = 0;
                     !matches && referenceIndex < assembly.assemblyReferences.Length;
                     referenceIndex++)
                {
                    matches = MatchesSearch(
                        _assemblySearch,
                        assembly.assemblyReferences[referenceIndex].name);
                }

                if (!matches)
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
            ValidateSceneCatalogEntries();
            ValidateSettingsComposition();
            ValidateAudioAddressables();
            ValidateBuildScenes();
            ValidateAssemblyDefinitions();
            ValidateCoreModules();
            ValidatePersistentServiceLayout();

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

        private void ValidatePersistentServiceLayout()
        {
            const string scenePath = "Assets/Scenes/Persistent.unity";

            if (!File.Exists(scenePath))
            {
                _results.Add(
                    new ValidationResult(
                        false,
                        "Persistent Services",
                        "Persistent scene is missing.",
                        null));
                return;
            }

            string yaml = File.ReadAllText(scenePath);
            string[,] installers =
            {
                { "b8124c33b7d440c0ad852596dcfdadca", "Shared Service Scope" },
                { "0253eb34d136438385b5771a1adfa51c", "Save" },
                { "7a0030419afc4330844e814be0184e2b", "Settings" },
                { "a725525924f64debbd9964fd3943e0ca", "Feature Flags" },
                { "7bb1eea47ff443cc8f29d122e073ec4a", "Scheduler" },
                { "88ecee3d77af48078f6949cc09bd7243", "Network" },
                { "737183eb791a4256b8e654bdb3a68684", "Localization" },
                { "3df4ce3c66f34104aa4796677d27fdc0", "GameObject Pool" },
                { "30cbe9cfac2f4c47876aaf745a395438", "Audio" }
            };

            for (int index = 0; index < installers.GetLength(0); index++)
            {
                string guid = installers[index, 0];
                string displayName = installers[index, 1];
                int count = CountOccurrences(yaml, "guid: " + guid);
                bool valid = count == 1;
                _results.Add(
                    new ValidationResult(
                        valid,
                        "Persistent: " + displayName,
                        valid
                            ? "Exactly one installer is present."
                            : $"Expected one installer, found {count}.",
                        scenePath));
            }
        }

        private void ValidateCoreModules()
        {
            string[] requiredModules =
            {
                "UnityArchitect.Systems.Events.EventModule",
                "UnityArchitect.Systems.Time.TimeModule",
                "UnityArchitect.Systems.Pooling.PoolingModule",
                "UnityArchitect.Platforms.Unity.Timing.UnityTimeModule",
                "UnityArchitect.Systems.FeatureFlags.FeatureFlagModule",
                "UnityArchitect.Platforms.Unity.Timing.UnitySchedulerModule",
                "UnityArchitect.Systems.Network.NetworkModule",
                "UnityArchitect.Platforms.Unity.Network.UnityNetworkModule",
                "UnityArchitect.Systems.Localization.LocalizationModule",
                "UnityArchitect.Platforms.Unity.Resource.UnityGameObjectPoolModule"
            };

            HashSet<string> discovered = new HashSet<string>();
            foreach (Type type in TypeCache.GetTypesDerivedFrom<IModule>())
            {
                discovered.Add(type.FullName);
            }

            for (int index = 0; index < requiredModules.Length; index++)
            {
                string moduleName = requiredModules[index];
                bool found = discovered.Contains(moduleName);
                _results.Add(
                    new ValidationResult(
                        found,
                        "Core Module: " + moduleName.Substring(moduleName.LastIndexOf('.') + 1),
                        found ? "Compiled and discoverable." : "Module is missing from compiled assemblies.",
                        null));
            }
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

        private void ValidateSettingsComposition()
        {
            Game.Settings.GameSettingsDefaults defaults =
                SettingsEditorUtility.FindDefaults();
            UnityArchitect.Platforms.Unity.Localization.LocalizationConfig localization =
                SettingsEditorUtility.FindLocalization();

            try
            {
                SettingsEditorUtility.Validate(defaults, localization);
                _results.Add(
                    new ValidationResult(
                        true,
                        "Settings Composition",
                        $"Defaults locale '{defaults.LanguageCode}' is registered.",
                        AssetDatabase.GetAssetPath(defaults)));
            }
            catch (Exception exception)
            {
                _results.Add(
                    new ValidationResult(
                        false,
                        "Settings Composition",
                        exception.Message,
                        defaults == null
                            ? null
                            : AssetDatabase.GetAssetPath(defaults)));
            }
        }

        private void ValidateAudioAddressables()
        {
            List<AudioEntryInfo> entries =
                new List<AudioEntryInfo>();
            List<string> issues =
                new List<string>();

            AudioEditorUtility.CollectEntries(
                entries,
                issues);

            if (issues.Count == 0)
            {
                _results.Add(
                    new ValidationResult(
                        true,
                        "Audio Addressables",
                        $"{entries.Count} direct AudioClip address(es) valid.",
                        null));
                return;
            }

            for (int index = 0; index < issues.Count; index++)
            {
                _results.Add(
                    new ValidationResult(
                        false,
                        "Audio Addressables",
                        issues[index],
                        null));
            }
        }

        private void ValidateSceneCatalogEntries()
        {
            string[] guids = AssetDatabase.FindAssets("t:SceneCatalog");
            if (guids.Length == 0)
            {
                _results.Add(
                    new ValidationResult(
                        false,
                        "Scene Catalog",
                        "No SceneCatalog asset was found.",
                        null));
                return;
            }

            for (int catalogIndex = 0;
                 catalogIndex < guids.Length;
                 catalogIndex++)
            {
                string catalogPath =
                    AssetDatabase.GUIDToAssetPath(guids[catalogIndex]);
                Game.Bootstrap.SceneCatalog catalog =
                    AssetDatabase.LoadAssetAtPath<
                        Game.Bootstrap.SceneCatalog>(catalogPath);
                if (catalog == null)
                {
                    continue;
                }

                for (int sceneIndex = 0;
                     sceneIndex < catalog.Scenes.Count;
                     sceneIndex++)
                {
                    UnityArchitect.GameFlow.Scene.GameScene scene =
                        catalog.Scenes[sceneIndex];
                    bool valid =
                        SceneCatalogEditorUtility.TryResolveScene(
                            scene,
                            out SceneAsset _,
                            out string scenePath,
                            out string groupName,
                            out string error);

                    _results.Add(
                        new ValidationResult(
                            valid,
                            "Catalog Scene: " +
                            (scene == null ? $"Entry {sceneIndex}" : scene.Id),
                            valid
                                ? $"{groupName} · {scenePath}"
                                : error,
                            valid ? scenePath : catalogPath));
                }
            }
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
                ValidationResult result = _results[index];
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

        private static string GetModuleLayer(Type moduleType)
        {
            string namespaceName = moduleType.Namespace ?? string.Empty;

            if (namespaceName.StartsWith(
                    "UnityArchitect.Platforms.Unity",
                    StringComparison.Ordinal))
            {
                return "Unity Adapter";
            }

            if (namespaceName.StartsWith(
                    "UnityArchitect.Systems",
                    StringComparison.Ordinal))
            {
                return "Engine Independent";
            }

            if (namespaceName.StartsWith(
                    "UnityArchitect.GameFlow",
                    StringComparison.Ordinal))
            {
                return "Game Flow";
            }

            return "Project";
        }

        private static int CountOccurrences(
            string value,
            string search)
        {
            int count = 0;
            int index = 0;

            while ((index = value.IndexOf(
                       search,
                       index,
                       StringComparison.Ordinal)) >= 0)
            {
                count++;
                index += search.Length;
            }

            return count;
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
