using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityArchitect.Platforms.Unity.Scene;

namespace UnityArchitect.Platforms.Unity.Scene.Editor
{
    [InitializeOnLoad]
    public static class SceneCatalogEditorUtility
    {
        private static bool _defaultCatalogResolved;
        private static SceneCatalog _defaultCatalog;
        private static AddressableAssetSettings _indexedSettings;
        private static Dictionary<string, SceneAddressRecord> _sceneAddresses;

        static SceneCatalogEditorUtility()
        {
            EditorApplication.projectChanged += InvalidateCaches;
            AddressableAssetSettings.OnModificationGlobal +=
                HandleAddressablesModification;
        }

        internal static event Action ActiveSelectionChanged;

        internal static string ActiveSelectionKey =>
            "UnityArchitect.Scene.ActiveConfig." + Hash128.Compute(Application.dataPath).ToString();

        internal static void SetActiveConfig(SceneCatalog config)
        {
            string guid = config == null ? string.Empty :
                AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(config));
            if (config != null && string.IsNullOrEmpty(guid))
            {
                throw new ArgumentException("Select a saved configuration asset.", nameof(config));
            }
            EditorPrefs.SetString(ActiveSelectionKey, guid);
            InvalidateCaches();
            ActiveSelectionChanged?.Invoke();
        }

        public static SceneCatalog FindDefaultCatalog()
        {
            if (_defaultCatalogResolved)
            {
                return _defaultCatalog;
            }
            if (EditorPrefs.HasKey(ActiveSelectionKey))
            {
                string guid = EditorPrefs.GetString(ActiveSelectionKey, string.Empty);
                _defaultCatalog = string.IsNullOrEmpty(guid) ? null :
                    AssetDatabase.LoadAssetAtPath<SceneCatalog>(AssetDatabase.GUIDToAssetPath(guid));
                _defaultCatalogResolved = true;
                return _defaultCatalog;
            }
            string[] guids = AssetDatabase.FindAssets("t:SceneCatalog");
            SceneCatalog config = guids.Length == 1
                ? AssetDatabase.LoadAssetAtPath<SceneCatalog>(AssetDatabase.GUIDToAssetPath(guids[0]))
                : null;
            if (config != null)
            {
                SetActiveConfig(config);
            }
            _defaultCatalog = config;
            _defaultCatalogResolved = true;
            return config;
        }

        public static SceneCatalog CreateCatalogAsset()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                throw new InvalidOperationException(
                    "Exit Play Mode before creating a SceneCatalog asset.");
            }

            SceneCatalog existing = FindDefaultCatalog();
            if (existing != null)
            {
                return existing;
            }

            string assetPath =
                EditorUtility.SaveFilePanelInProject(
                    "Create Scene Catalog",
                    "SceneCatalog",
                    "asset",
                    "Choose the project folder and name for the SceneCatalog asset.",
                    "Assets");
            if (string.IsNullOrEmpty(assetPath))
            {
                return null;
            }

            if (!assetPath.StartsWith(
                    "Assets/",
                    StringComparison.Ordinal) ||
                !string.IsNullOrEmpty(
                    AssetDatabase.AssetPathToGUID(assetPath)))
            {
                throw new InvalidOperationException(
                    $"Cannot create SceneCatalog at '{assetPath}'. Choose " +
                    "an unused path inside the project's Assets folder.");
            }

            SceneCatalog catalog =
                ScriptableObject.CreateInstance<SceneCatalog>();
            try
            {
                AssetDatabase.CreateAsset(catalog, assetPath);
            }
            catch
            {
                UnityEngine.Object.DestroyImmediate(catalog);
                throw;
            }

            Undo.RegisterCreatedObjectUndo(
                catalog,
                "Create Scene Catalog");
            AssetDatabase.SaveAssets();
            SetActiveConfig(catalog);
            Selection.activeObject = catalog;
            EditorGUIUtility.PingObject(catalog);
            return catalog;
        }

        public static AddressableAssetSettings
            CreateDefaultAddressableSettings()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode ||
                EditorApplication.isCompiling ||
                EditorApplication.isUpdating)
            {
                throw new InvalidOperationException(
                    "Wait for the Editor to be idle and exit Play Mode " +
                    "before creating Addressables Settings.");
            }

            AddressableAssetSettings existing =
                AddressableAssetSettingsDefaultObject.Settings;
            if (existing != null)
            {
                return existing;
            }

            AddressableAssetSettings settings =
                AddressableAssetSettingsDefaultObject.GetSettings(true);
            if (settings == null)
            {
                throw new InvalidOperationException(
                    "Addressables did not create its default settings asset.");
            }

            AssetDatabase.SaveAssets();
            InvalidateSceneIndex();
            Selection.activeObject = settings;
            EditorGUIUtility.PingObject(settings);
            return settings;
        }

        public static bool TryResolveScene(
            GameScene scene,
            out SceneAsset sceneAsset,
            out string scenePath,
            out string groupName,
            out string error)
        {
            sceneAsset = null;
            scenePath = null;
            groupName = null;

            if (scene == null)
            {
                error = "GameScene is null.";
                return false;
            }

            AddressableAssetSettings settings =
                AddressableAssetSettingsDefaultObject.Settings;
            if (settings == null)
            {
                error = "AddressableAssetSettings is not configured.";
                return false;
            }

            EnsureSceneIndex(settings);
            string address = scene.Address ?? string.Empty;
            if (!_sceneAddresses.TryGetValue(
                    address,
                    out SceneAddressRecord record))
            {
                error =
                    $"Address '{scene.Address}' is not present in Addressables settings.";
                return false;
            }

            if (record.Duplicate)
            {
                error =
                    $"Address '{scene.Address}' exists more than once " +
                    "in Addressables settings.";
                return false;
            }

            record.ResolveAsset();
            scenePath = record.ScenePath;
            sceneAsset = record.SceneAsset;
            groupName = record.GroupName;

            if (sceneAsset == null)
            {
                error =
                    $"Address '{scene.Address}' does not reference a SceneAsset.";
                return false;
            }

            error = null;
            return true;
        }

        internal static SceneOption[] GetSceneOptions()
        {
            AddressableAssetSettings settings =
                AddressableAssetSettingsDefaultObject.Settings;
            if (settings == null)
            {
                return Array.Empty<SceneOption>();
            }

            EnsureSceneIndex(settings);
            List<SceneOption> options = new List<SceneOption>();
            foreach (KeyValuePair<string, SceneAddressRecord> pair in
                     _sceneAddresses)
            {
                SceneAddressRecord record = pair.Value;
                if (record.Duplicate)
                {
                    continue;
                }

                record.ResolveAsset();
                if (record.SceneAsset != null)
                {
                    options.Add(new SceneOption(
                        pair.Key,
                        record.SceneAsset,
                        record.ScenePath,
                        record.GroupName));
                }
            }

            options.Sort((left, right) => string.Compare(
                left.Address,
                right.Address,
                StringComparison.OrdinalIgnoreCase));
            return options.ToArray();
        }

        internal static void InvalidateCaches()
        {
            _defaultCatalogResolved = false;
            _defaultCatalog = null;
            InvalidateSceneIndex();
        }

        private static void InvalidateSceneIndex()
        {
            _indexedSettings = null;
            _sceneAddresses = null;
        }

        private static void HandleAddressablesModification(
            AddressableAssetSettings settings,
            AddressableAssetSettings.ModificationEvent modificationEvent,
            object eventData) => InvalidateSceneIndex();

        private static void EnsureSceneIndex(
            AddressableAssetSettings settings)
        {
            if (_sceneAddresses != null && _indexedSettings == settings)
            {
                return;
            }

            var records = new Dictionary<string, SceneAddressRecord>(
                StringComparer.Ordinal);
            IReadOnlyList<AddressableAssetGroup> groups = settings.groups;

            for (int groupIndex = 0;
                 groupIndex < groups.Count;
                 groupIndex++)
            {
                AddressableAssetGroup group = groups[groupIndex];
                if (group == null)
                {
                    continue;
                }

                foreach (AddressableAssetEntry entry in group.entries)
                {
                    if (entry == null)
                    {
                        continue;
                    }

                    string entryAddress = entry.address ?? string.Empty;
                    if (records.TryGetValue(
                            entryAddress,
                            out SceneAddressRecord existing))
                    {
                        existing.Duplicate = true;
                        continue;
                    }

                    records.Add(
                        entryAddress,
                        new SceneAddressRecord(
                            entry.guid,
                            group.Name));
                }
            }

            _indexedSettings = settings;
            _sceneAddresses = records;
        }

        private sealed class SceneAddressRecord
        {
            private readonly string _guid;
            private bool _assetResolved;

            public string GroupName { get; }
            public bool Duplicate { get; set; }
            public string ScenePath { get; private set; }
            public SceneAsset SceneAsset { get; private set; }

            public SceneAddressRecord(string guid, string groupName)
            {
                _guid = guid;
                GroupName = groupName;
            }

            public void ResolveAsset()
            {
                if (_assetResolved)
                {
                    return;
                }

                ScenePath = AssetDatabase.GUIDToAssetPath(_guid);
                SceneAsset =
                    AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath);
                _assetResolved = true;
            }
        }

        internal readonly struct SceneOption
        {
            public string Address { get; }
            public SceneAsset Asset { get; }
            public string Path { get; }
            public string GroupName { get; }

            public SceneOption(
                string address,
                SceneAsset asset,
                string path,
                string groupName)
            {
                Address = address;
                Asset = asset;
                Path = path;
                GroupName = groupName;
            }
        }

        public static bool OpenScene(GameScene scene)
        {
            if (!TryResolveScene(
                    scene,
                    out SceneAsset _,
                    out string scenePath,
                    out string _,
                    out string error))
            {
                EditorUtility.DisplayDialog(
                    "Open Catalog Scene",
                    error,
                    "OK");
                return false;
            }

            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog(
                    "Open Catalog Scene",
                    "Exit Play Mode before opening another scene.",
                    "OK");
                return false;
            }

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return false;
            }

            EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            return true;
        }

        public static bool IsCatalogScenePath(string scenePath)
        {
            if (string.IsNullOrEmpty(scenePath))
            {
                return false;
            }

            string[] catalogGuids =
                AssetDatabase.FindAssets("t:SceneCatalog");

            for (int catalogIndex = 0;
                 catalogIndex < catalogGuids.Length;
                 catalogIndex++)
            {
                SceneCatalog catalog =
                    AssetDatabase.LoadAssetAtPath<SceneCatalog>(
                        AssetDatabase.GUIDToAssetPath(
                            catalogGuids[catalogIndex]));
                if (catalog == null)
                {
                    continue;
                }

                for (int sceneIndex = 0;
                     sceneIndex < catalog.Scenes.Count;
                     sceneIndex++)
                {
                    if (TryResolveScene(
                            catalog.Scenes[sceneIndex],
                            out SceneAsset _,
                            out string candidatePath,
                            out string _,
                            out string _) &&
                        string.Equals(
                            candidatePath,
                            scenePath,
                            StringComparison.OrdinalIgnoreCase))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        public static SceneAsset FindBootstrapScene(
            out string scenePath)
        {
            EditorBuildSettingsScene[] buildScenes =
                EditorBuildSettings.scenes;

            for (int index = 0; index < buildScenes.Length; index++)
            {
                EditorBuildSettingsScene buildScene = buildScenes[index];
                if (!buildScene.enabled ||
                    !string.Equals(
                        System.IO.Path.GetFileNameWithoutExtension(
                            buildScene.path),
                        "Bootstrap",
                        StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                SceneAsset sceneAsset =
                    AssetDatabase.LoadAssetAtPath<SceneAsset>(
                        buildScene.path);
                if (sceneAsset != null)
                {
                    scenePath = buildScene.path;
                    return sceneAsset;
                }
            }

            scenePath = null;
            return null;
        }
    }

    [InitializeOnLoad]
    internal static class SceneCatalogPlayModeCoordinator
    {
        private const string EnabledPreference =
            "UnityArchitect.SceneCatalog.PlayThroughBootstrap";
        private const string OverrideSession =
            "UnityArchitect.SceneCatalog.OverrideActive";
        private const string PreviousStartSceneSession =
            "UnityArchitect.SceneCatalog.PreviousStartScene";

        static SceneCatalogPlayModeCoordinator()
        {
            EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        public static bool Enabled
        {
            get => EditorPrefs.GetBool(EnabledPreference, true);
            set => EditorPrefs.SetBool(EnabledPreference, value);
        }

        [MenuItem(
            "Tools/Unity Architect/Scenes/Play Catalog Scenes Through Bootstrap")]
        private static void ToggleEnabled()
        {
            Enabled = !Enabled;
        }

        [MenuItem(
            "Tools/Unity Architect/Scenes/Play Catalog Scenes Through Bootstrap",
            true)]
        private static bool ValidateToggleEnabled()
        {
            Menu.SetChecked(
                "Tools/Unity Architect/Scenes/Play Catalog Scenes Through Bootstrap",
                Enabled);
            return true;
        }

        public static void Play(GameScene scene)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                return;
            }

            if (!SceneCatalogEditorUtility.OpenScene(scene) ||
                !TryApplyBootstrapOverride(true))
            {
                return;
            }

            EditorApplication.EnterPlaymode();
        }

        private static void OnPlayModeChanged(
            PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.ExitingEditMode && Enabled)
            {
                string activePath =
                    SceneManager.GetActiveScene().path;
                if (SceneCatalogEditorUtility.IsCatalogScenePath(activePath))
                {
                    TryApplyBootstrapOverride(false);
                }
            }
            else if (state == PlayModeStateChange.EnteredEditMode)
            {
                RestorePreviousStartScene();
            }
        }

        private static bool TryApplyBootstrapOverride(
            bool showDialog)
        {
            SceneAsset bootstrap =
                SceneCatalogEditorUtility.FindBootstrapScene(
                    out string bootstrapPath);
            if (bootstrap == null)
            {
                const string message =
                    "An enabled Bootstrap scene was not found in Build Settings.";
                if (showDialog)
                {
                    EditorUtility.DisplayDialog(
                        "Play Catalog Scene",
                        message,
                        "OK");
                }
                else
                {
                    Debug.LogError(message);
                    EditorApplication.ExitPlaymode();
                }

                return false;
            }

            if (!SessionState.GetBool(OverrideSession, false))
            {
                SceneAsset previous =
                    EditorSceneManager.playModeStartScene;
                SessionState.SetString(
                    PreviousStartSceneSession,
                    previous == null
                        ? string.Empty
                        : AssetDatabase.GetAssetPath(previous));
                SessionState.SetBool(OverrideSession, true);
            }

            EditorSceneManager.playModeStartScene = bootstrap;
            Debug.Log(
                $"Playing catalog scene through Bootstrap: {bootstrapPath}");
            return true;
        }

        private static void RestorePreviousStartScene()
        {
            if (!SessionState.GetBool(OverrideSession, false))
            {
                return;
            }

            string previousPath =
                SessionState.GetString(
                    PreviousStartSceneSession,
                    string.Empty);
            EditorSceneManager.playModeStartScene =
                string.IsNullOrEmpty(previousPath)
                    ? null
                    : AssetDatabase.LoadAssetAtPath<SceneAsset>(
                        previousPath);

            SessionState.EraseBool(OverrideSession);
            SessionState.EraseString(PreviousStartSceneSession);
        }
    }
}
