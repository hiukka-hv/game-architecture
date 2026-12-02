using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;
using UnityArchitect.Platforms.Unity.Scene;

namespace UnityArchitect.Platforms.Unity.Scene.Editor
{
    internal sealed class SceneAuthoringWizard :
        EditorWindow
    {
        private enum AuthoringMode
        {
            Create = 0,
            Register = 1,
            Repair = 2
        }

        [SerializeField]
        private AuthoringMode _mode;

        [SerializeField]
        private SceneCatalog _catalog;

        [SerializeField]
        private SceneAsset _sceneAsset;

        [SerializeField]
        private GameScene _existingConfig;

        [SerializeField]
        private string _sceneName = "NewScene";

        [SerializeField]
        private string _scenePath =
            "Assets/Game/Scenes/NewScene.unity";

        [SerializeField]
        private string _configPath =
            "Assets/Game/Configs/Scenes/NewSceneScene.asset";

        [SerializeField]
        private string _id = "newScene";

        [SerializeField]
        private string _address = ToDefaultAddress("NewScene");

        [SerializeField]
        private SceneAuthoringTemplate _template;

        [SerializeField]
        private string _groupName = "Scenes";

        private string[] _groupNames =
            Array.Empty<string>();

        private Vector2 _scroll;

        public static void OpenCreate(
            SceneCatalog catalog)
        {
            SceneAuthoringWizard window =
                GetWindow<SceneAuthoringWizard>(true);
            window.Initialize(
                AuthoringMode.Create,
                catalog,
                null);
        }

        public static void OpenRegister(
            SceneCatalog catalog)
        {
            SceneAuthoringWizard window =
                GetWindow<SceneAuthoringWizard>(true);
            window.Initialize(
                AuthoringMode.Register,
                catalog,
                null);
        }

        public static void OpenRepair(
            SceneCatalog catalog,
            GameScene config)
        {
            SceneAuthoringWizard window =
                GetWindow<SceneAuthoringWizard>(true);
            window.Initialize(
                AuthoringMode.Repair,
                catalog,
                config);
        }

        private void Initialize(
            AuthoringMode mode,
            SceneCatalog catalog,
            GameScene config)
        {
            _mode = mode;
            _catalog = catalog;
            _existingConfig = config;
            _sceneAsset = null;

            if (mode == AuthoringMode.Create)
            {
                ApplyNamingDefaults("NewScene");
                _template =
                    SceneAuthoringTemplate.Basic;
            }
            else if (mode == AuthoringMode.Register)
            {
                ApplyNamingDefaults("NewScene");
                _template =
                    SceneAuthoringTemplate.Basic;
            }
            else
            {
                if (config == null)
                {
                    throw new ArgumentNullException(
                        nameof(config));
                }

                _sceneName =
                    GetConfigBaseName(config);
                _id = config.Id;
                _address = config.Address;
                _configPath =
                    AssetDatabase.GetAssetPath(config);
                _template =
                    config.Persistent
                        ? SceneAuthoringTemplate.SharedPersistent
                        : SceneAuthoringTemplate.Basic;
            }

            RefreshGroups();
            titleContent =
                new GUIContent(
                    GetTitle());
            minSize =
                new Vector2(520f, 520f);
            maxSize =
                new Vector2(760f, 860f);
            Show();
        }

        private void OnEnable()
        {
            titleContent =
                new GUIContent(
                    GetTitle());
            minSize =
                new Vector2(520f, 520f);
            RefreshGroups();
        }

        private void OnFocus()
        {
            RefreshGroups();
        }

        private void OnGUI()
        {
            _scroll =
                EditorGUILayout.BeginScrollView(
                    _scroll);

            EditorGUILayout.Space(EditorUiMetrics.OuterPadding);
            EditorUiLayout.DrawPageHeader(
                GetTitle(),
                GetDescription());

            if (EditorApplication
                    .isPlayingOrWillChangePlaymode)
            {
                EditorGUILayout.HelpBox(
                    "Exit Play Mode before changing scene assets.",
                    MessageType.Warning);
            }

            _catalog =
                (SceneCatalog)EditorGUILayout.ObjectField(
                    "Catalog",
                    _catalog,
                    typeof(SceneCatalog),
                    false);

            if (_mode != AuthoringMode.Create)
            {
                DrawExistingSceneField();
            }
            else
            {
                DrawCreateNameField();
            }

            EditorGUILayout.Space(EditorUiMetrics.SectionSpacing);
            EditorUiLayout.DrawSectionHeader("Runtime Identity");

            using (new EditorGUI.DisabledScope(
                       _mode == AuthoringMode.Repair))
            {
                _id =
                    EditorGUILayout.TextField(
                        "Scene ID",
                        _id);
                _address =
                    EditorGUILayout.TextField(
                        "Address",
                        _address);
            }

            _template =
                (SceneAuthoringTemplate)
                EditorGUILayout.EnumPopup(
                    "Template",
                    _template);

            DrawGroupPopup();

            EditorGUILayout.Space(EditorUiMetrics.SectionSpacing);
            EditorUiLayout.DrawSectionHeader("Asset Paths");

            using (new EditorGUI.DisabledScope(
                       _mode != AuthoringMode.Create))
            {
                _scenePath = DrawAssetPathField(
                    "Scene",
                    _scenePath,
                    "unity",
                    "Choose Scene Path",
                    "Choose the project folder and filename for the scene.");
            }

            using (new EditorGUI.DisabledScope(
                       _mode == AuthoringMode.Repair))
            {
                _configPath = DrawAssetPathField(
                    "GameScene Config",
                    _configPath,
                    "asset",
                    "Choose GameScene Config Path",
                    "Choose the project folder and filename for the GameScene config.");
            }

            DrawPreview();

            EditorGUILayout.Space(12f);

            SceneAuthoringRequest request =
                CreateRequest();
            bool valid =
                SceneAuthoringService.TryValidate(
                    request,
                    out string validationError);

            if (!valid)
            {
                EditorGUILayout.HelpBox(
                    validationError,
                    MessageType.Error);
            }
            else
            {
                EditorGUILayout.HelpBox(
                    "Preflight passed. The operation will create or update " +
                    "the scene structure, Addressables entry, GameScene " +
                    "config, and catalog registration as one setup.",
                    MessageType.Info);
            }

            using (new EditorGUI.DisabledScope(
                       !valid ||
                       EditorApplication
                           .isPlayingOrWillChangePlaymode))
            {
                if (EditorUiLayout.PrimaryButton(GetActionLabel()))
                {
                    Execute(request);
                }
            }

            EditorGUILayout.Space(8f);
            EditorGUILayout.EndScrollView();
        }

        private void DrawCreateNameField()
        {
            EditorGUI.BeginChangeCheck();
            string newName =
                EditorGUILayout.TextField(
                    "Scene Name",
                    _sceneName);
            if (EditorGUI.EndChangeCheck())
            {
                string previousName = _sceneName;
                _sceneName = newName;
                UpdateDerivedNames(
                    previousName,
                    newName);
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.FlexibleSpace();
                if (EditorUiLayout.CompactButton(
                        "Apply Naming Defaults",
                        142f))
                {
                    ApplyNamingDefaults(_sceneName);
                    GUI.FocusControl(null);
                }
            }
        }

        private void DrawExistingSceneField()
        {
            EditorGUI.BeginChangeCheck();
            SceneAsset selected =
                (SceneAsset)EditorGUILayout.ObjectField(
                    "Scene Asset",
                    _sceneAsset,
                    typeof(SceneAsset),
                    false);
            if (!EditorGUI.EndChangeCheck())
            {
                return;
            }

            _sceneAsset = selected;
            if (selected == null)
            {
                return;
            }

            string path =
                AssetDatabase.GetAssetPath(selected);
            _scenePath = path;

            if (_mode == AuthoringMode.Repair)
            {
                return;
            }

            string name =
                Path.GetFileNameWithoutExtension(path);
            ApplyNamingDefaults(name);
            _scenePath = path;
        }

        private void DrawGroupPopup()
        {
            if (AddressableAssetSettingsDefaultObject.Settings == null)
            {
                EditorGUILayout.HelpBox(
                    "AddressableAssetSettings is not configured.",
                    MessageType.Error);

                using (new EditorGUI.DisabledScope(
                           EditorApplication
                               .isPlayingOrWillChangePlaymode ||
                           EditorApplication.isCompiling ||
                           EditorApplication.isUpdating))
                {
                    if (EditorUiLayout.PrimaryButton(
                            "Create Addressables Settings"))
                    {
                        CreateAddressableSettings();
                    }
                }

                return;
            }

            if (_groupNames.Length == 0)
            {
                EditorGUILayout.HelpBox(
                    "No Addressable groups are available.",
                    MessageType.Error);
                return;
            }

            int selectedIndex =
                Array.IndexOf(
                    _groupNames,
                    _groupName);
            if (selectedIndex < 0)
            {
                selectedIndex = 0;
            }

            selectedIndex =
                EditorGUILayout.Popup(
                    "Addressable Group",
                    selectedIndex,
                    _groupNames);
            _groupName =
                _groupNames[selectedIndex];
        }

        private void CreateAddressableSettings()
        {
            try
            {
                SceneCatalogEditorUtility
                    .CreateDefaultAddressableSettings();
                RefreshGroups();
                Repaint();
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                EditorUtility.DisplayDialog(
                    "Create Addressables Settings",
                    exception.Message,
                    "OK");
            }
        }

        private static string DrawAssetPathField(
            string label,
            string currentPath,
            string extension,
            string title,
            string message)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                string editedPath =
                    EditorGUILayout.TextField(
                        label,
                        currentPath);
                if (!EditorUiLayout.CompactButton("...", 30f))
                {
                    return editedPath;
                }

                string directory =
                    Path.GetDirectoryName(editedPath)?.Replace('\\', '/');
                if (string.IsNullOrEmpty(directory) ||
                    (!string.Equals(
                         directory,
                         "Assets",
                         StringComparison.Ordinal) &&
                     !directory.StartsWith(
                         "Assets/",
                         StringComparison.Ordinal)))
                {
                    directory = "Assets";
                }

                while (!AssetDatabase.IsValidFolder(directory) &&
                       !string.Equals(
                           directory,
                           "Assets",
                           StringComparison.Ordinal))
                {
                    directory =
                        Path.GetDirectoryName(directory)?.Replace('\\', '/') ??
                        "Assets";
                }

                string defaultName =
                    Path.GetFileNameWithoutExtension(editedPath);
                if (string.IsNullOrWhiteSpace(defaultName))
                {
                    defaultName = "NewScene";
                }

                string selectedPath =
                    EditorUtility.SaveFilePanelInProject(
                        title,
                        defaultName,
                        extension,
                        message,
                        directory);
                return string.IsNullOrEmpty(selectedPath)
                    ? editedPath
                    : selectedPath;
            }
        }

        private void DrawPreview()
        {
            EditorGUILayout.Space(8f);
            using (new EditorGUILayout.VerticalScope(
                       EditorStyles.helpBox))
            {
                EditorUiLayout.DrawSectionHeader("Setup Preview");
                EditorGUILayout.LabelField(
                    "Persistent",
                    (_template ==
                     SceneAuthoringTemplate.SharedPersistent)
                        ? "Yes"
                        : "No");
                EditorGUILayout.LabelField(
                    "Scene Root",
                    _sceneName + "SceneRoot");
                EditorGUILayout.LabelField(
                    "Service Scope",
                    GetScopeLabel(_template));
            }
        }

        private void Execute(
            SceneAuthoringRequest request)
        {
            try
            {
                SceneAuthoringResult result =
                    SceneAuthoringService.Execute(
                        request);

                EditorGUIUtility.PingObject(
                    result.Config);
                Selection.activeObject =
                    result.Config;

                EditorUtility.DisplayDialog(
                    GetTitle(),
                    $"Scene setup completed.\n\n" +
                    $"Scene: {AssetDatabase.GetAssetPath(result.Scene)}\n" +
                    $"Config: {AssetDatabase.GetAssetPath(result.Config)}\n" +
                    $"Address: {result.Config.Address}",
                    "OK");

                Close();
            }
            catch (OperationCanceledException)
            {
                // The user cancelled Unity's save prompt.
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                EditorUtility.DisplayDialog(
                    GetTitle(),
                    exception.Message,
                    "OK");
            }
        }

        private SceneAuthoringRequest CreateRequest()
        {
            return new SceneAuthoringRequest
            {
                Catalog = _catalog,
                ExistingScene =
                    _mode == AuthoringMode.Create
                        ? null
                        : _sceneAsset,
                ExistingConfig =
                    _mode == AuthoringMode.Repair
                        ? _existingConfig
                        : null,
                SceneName = _sceneName,
                ScenePath = _scenePath,
                ConfigPath = _configPath,
                Id = _id,
                Address = _address,
                GroupName = _groupName,
                Template = _template
            };
        }

        private void RefreshGroups()
        {
            AddressableAssetSettings settings =
                AddressableAssetSettingsDefaultObject.Settings;
            if (settings == null)
            {
                _groupNames =
                    Array.Empty<string>();
                return;
            }

            List<string> names =
                new List<string>();
            IReadOnlyList<AddressableAssetGroup> groups =
                settings.groups;
            for (int index = 0;
                 index < groups.Count;
                 index++)
            {
                AddressableAssetGroup group =
                    groups[index];
                if (group != null)
                {
                    names.Add(group.Name);
                }
            }

            names.Sort(
                StringComparer.Ordinal);
            _groupNames =
                names.ToArray();

            if (_groupNames.Length > 0 &&
                Array.IndexOf(
                    _groupNames,
                    _groupName) < 0)
            {
                _groupName =
                    Array.IndexOf(
                        _groupNames,
                        "Scenes") >= 0
                        ? "Scenes"
                        : _groupNames[0];
            }
        }

        private void ApplyNamingDefaults(
            string sceneName)
        {
            string normalized =
                string.IsNullOrWhiteSpace(sceneName)
                    ? "NewScene"
                    : sceneName.Trim();

            _sceneName = normalized;
            _scenePath =
                $"Assets/Game/Scenes/{normalized}.unity";
            _configPath =
                $"Assets/Game/Configs/Scenes/{normalized}Scene.asset";
            _id =
                ToCamelCase(normalized);
            _address =
                ToDefaultAddress(normalized);
        }

        private void UpdateDerivedNames(
            string previousName,
            string currentName)
        {
            string previous =
                string.IsNullOrWhiteSpace(previousName)
                    ? "NewScene"
                    : previousName.Trim();
            string current =
                string.IsNullOrWhiteSpace(currentName)
                    ? currentName
                    : currentName.Trim();

            if (string.Equals(
                    _scenePath,
                    $"Assets/Game/Scenes/{previous}.unity",
                    StringComparison.Ordinal))
            {
                _scenePath =
                    $"Assets/Game/Scenes/{current}.unity";
            }

            if (string.Equals(
                    _configPath,
                    $"Assets/Game/Configs/Scenes/{previous}Scene.asset",
                    StringComparison.Ordinal))
            {
                _configPath =
                    $"Assets/Game/Configs/Scenes/{current}Scene.asset";
            }

            if (string.Equals(
                    _id,
                    ToCamelCase(previous),
                    StringComparison.Ordinal))
            {
                _id =
                    ToCamelCase(current);
            }

            if (string.Equals(
                    _address,
                    ToDefaultAddress(previous),
                    StringComparison.Ordinal))
            {
                _address =
                    ToDefaultAddress(current);
            }
        }

        // Runtime identifiers use lowercase slash paths, independent of the
        // scene file name's casing.
        private static string ToDefaultAddress(
            string sceneName)
        {
            return "scenes/" +
                   (sceneName ?? string.Empty).ToLowerInvariant();
        }

        private string GetTitle()
        {
            switch (_mode)
            {
                case AuthoringMode.Register:
                    return "Register Scene";

                case AuthoringMode.Repair:
                    return "Repair Scene Setup";

                default:
                    return "Create Scene";
            }
        }

        private string GetDescription()
        {
            switch (_mode)
            {
                case AuthoringMode.Register:
                    return "Register an existing SceneAsset with a valid " +
                           "UnitySceneRoot, Addressables, GameScene config, " +
                           "and the selected catalog.";

                case AuthoringMode.Repair:
                    return "Select the SceneAsset that belongs to this " +
                           "GameScene config. Identity values remain fixed " +
                           "while structure and Addressables registration are repaired.";

                default:
                    return "Create a scene and connect every required runtime " +
                           "asset in one validated operation.";
            }
        }

        private string GetActionLabel()
        {
            switch (_mode)
            {
                case AuthoringMode.Register:
                    return "Register Scene";

                case AuthoringMode.Repair:
                    return "Repair Scene Setup";

                default:
                    return "Create Scene Setup";
            }
        }

        private static string GetScopeLabel(
            SceneAuthoringTemplate template)
        {
            switch (template)
            {
                case SceneAuthoringTemplate.LocalServices:
                    return nameof(
                        UnityArchitect.Platforms.Unity.Scene
                            .UnityLocalSceneServiceScope);

                case SceneAuthoringTemplate.SharedPersistent:
                    return nameof(
                        UnityArchitect.Platforms.Unity.Scene
                            .UnitySharedSceneServiceScope);

                default:
                    return "None";
            }
        }

        private static string GetConfigBaseName(
            GameScene config)
        {
            const string suffix = "Scene";
            string configName = config.name;

            return configName.EndsWith(
                    suffix,
                    StringComparison.Ordinal) &&
                   configName.Length > suffix.Length
                ? configName.Substring(
                    0,
                    configName.Length - suffix.Length)
                : configName;
        }

        private static string ToCamelCase(
            string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return value;
            }

            if (value.Length == 1)
            {
                return value.ToLowerInvariant();
            }

            return char.ToLowerInvariant(value[0]) +
                   value.Substring(1);
        }
    }
}
