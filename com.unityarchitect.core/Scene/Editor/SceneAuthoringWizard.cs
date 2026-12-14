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
    internal sealed partial class SceneAuthoringWizard :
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
            "Assets/Game/NewScene/Scenes/NewScene.unity";

        [SerializeField]
        private string _configPath =
            "Assets/Game/NewScene/Configs/NewSceneScene.asset";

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

        public static void OpenCreate(SceneCatalog catalog)
        {
            SceneAuthoringWizard window =
                GetWindow<SceneAuthoringWizard>(true);
            window.Initialize(AuthoringMode.Create, catalog, null);
        }

        public static void OpenRegister(SceneCatalog catalog)
        {
            SceneAuthoringWizard window =
                GetWindow<SceneAuthoringWizard>(true);
            window.Initialize(AuthoringMode.Register, catalog, null);
        }

        public static void OpenRepair(SceneCatalog catalog, GameScene config)
        {
            SceneAuthoringWizard window =
                GetWindow<SceneAuthoringWizard>(true);
            window.Initialize(AuthoringMode.Repair, catalog, config);
        }

        private void Initialize(AuthoringMode mode, SceneCatalog catalog, GameScene config)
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
                    throw new ArgumentNullException(nameof(config));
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
                new GUIContent(GetTitle());
            minSize =
                new Vector2(520f, 520f);
            maxSize =
                new Vector2(760f, 860f);
            Show();
        }

        private void OnEnable()
        {
            titleContent =
                new GUIContent(GetTitle());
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
            _scroll = EditorGUILayout.BeginScrollView(_scroll);

            EditorGUILayout.Space(EditorUiMetrics.OuterPadding);
            EditorUiLayout.DrawPageHeader(GetTitle(), GetDescription());

            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorGUILayout.HelpBox("Exit Play Mode before changing scene assets.", MessageType.Warning);
            }

            _catalog = (SceneCatalog)EditorGUILayout.ObjectField("Catalog", _catalog, typeof(SceneCatalog), false);

            if (_mode != AuthoringMode.Create)
            {
                DrawExistingSceneField();
            }
            else
            {
                DrawCreateNameField();
            }

            DrawRuntimeIdentity();
            DrawAssetPaths();
            DrawPreview();

            EditorGUILayout.Space(12f);
            DrawActionFooter();

            EditorGUILayout.Space(EditorUiMetrics.OuterPadding);
            EditorGUILayout.EndScrollView();
        }

        private void Execute(SceneAuthoringRequest request)
        {
            try
            {
                SceneAuthoringResult result =
                    SceneAuthoringService.Execute(request);

                EditorGUIUtility.PingObject(result.Config);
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
                EditorUtility.DisplayDialog(GetTitle(), exception.Message, "OK");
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

            names.Sort(StringComparer.Ordinal);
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
    }
}
