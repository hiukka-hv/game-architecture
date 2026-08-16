using System;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Scene;

namespace UnityArchitect.Platforms.Unity.Scene.Editor
{
    public sealed class SceneCatalogWindow : EditorWindow
    {
        private SceneCatalog _catalog;
        private Vector2 _scroll;
        private string _search = string.Empty;
        private bool _catalogAssetExists;

        [MenuItem("Tools/Unity Architect/Scenes/Scene Catalog")]
        public static void Open()
        {
            SceneCatalogWindow window =
                GetWindow<SceneCatalogWindow>();
            window.titleContent = new GUIContent("Scene Catalog");
            window.minSize = new Vector2(620f, 380f);
            window.Show();
        }

        private void OnEnable()
        {
            titleContent = new GUIContent("Scene Catalog");
            minSize = new Vector2(620f, 380f);
            EditorApplication.projectChanged -= HandleProjectChanged;
            EditorApplication.projectChanged += HandleProjectChanged;
            RefreshCatalogState();
        }

        private void OnDisable()
        {
            EditorApplication.projectChanged -= HandleProjectChanged;
            EditorApplication.delayCall -= RefreshAfterProjectChanged;
        }

        private void HandleProjectChanged()
        {
            SceneCatalogEditorUtility.InvalidateCaches();
            EditorApplication.delayCall -= RefreshAfterProjectChanged;
            EditorApplication.delayCall += RefreshAfterProjectChanged;
        }

        private void RefreshAfterProjectChanged()
        {
            EditorApplication.delayCall -= RefreshAfterProjectChanged;

            if (this == null)
            {
                return;
            }

            RefreshCatalogState();
            Repaint();
        }

        private void RefreshCatalogState()
        {
            SceneCatalog existing =
                SceneCatalogEditorUtility.FindDefaultCatalog();
            _catalogAssetExists = existing != null;
            if (_catalog == null)
            {
                _catalog = existing;
            }
        }

        private void OnGUI()
        {
            EditorGUILayout.Space(8f);
            EditorGUILayout.LabelField(
                "Scene Catalog",
                EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Open Addressable scenes from the catalog. Play always starts " +
                "Bootstrap first so services and GameFlow remain valid.",
                MessageType.Info);

            using (new EditorGUILayout.HorizontalScope())
            {
                _catalog = (SceneCatalog)EditorGUILayout.ObjectField(
                    "Catalog",
                    _catalog,
                    typeof(SceneCatalog),
                    false);

                if (_catalog != null)
                {
                    _catalogAssetExists = true;
                }

                if (!_catalogAssetExists)
                {
                    using (new EditorGUI.DisabledScope(
                               EditorApplication
                                   .isPlayingOrWillChangePlaymode))
                    {
                        if (GUILayout.Button(
                                "Create...",
                                GUILayout.Width(82f)))
                        {
                            CreateCatalog();
                        }
                    }
                }
            }

            bool playThroughBootstrap =
                EditorGUILayout.ToggleLeft(
                    "Automatically play catalog scenes through Bootstrap",
                    SceneCatalogPlayModeCoordinator.Enabled);
            if (playThroughBootstrap !=
                SceneCatalogPlayModeCoordinator.Enabled)
            {
                SceneCatalogPlayModeCoordinator.Enabled =
                    playThroughBootstrap;
            }

            DrawSearch();

            if (_catalog == null)
            {
                EditorGUILayout.HelpBox(
                    "Assign or create a SceneCatalog asset.",
                    MessageType.Warning);
                return;
            }

            DrawAuthoringActions(_catalog);
            DrawValidation(_catalog);

            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            int visibleCount = 0;

            for (int index = 0;
                 index < _catalog.Scenes.Count;
                 index++)
            {
                GameScene scene = _catalog.Scenes[index];
                if (!MatchesSearch(scene))
                {
                    continue;
                }

                DrawScene(_catalog, scene, index);
                visibleCount++;
            }

            if (visibleCount == 0)
            {
                EditorGUILayout.HelpBox(
                    "No catalog scene matches the current search.",
                    MessageType.None);
            }

            EditorGUILayout.EndScrollView();
        }

        private void CreateCatalog()
        {
            try
            {
                SceneCatalog created =
                    SceneCatalogEditorUtility.CreateCatalogAsset();
                if (created == null)
                {
                    return;
                }

                _catalog = created;
                _catalogAssetExists = true;
                _scroll = Vector2.zero;
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                EditorUtility.DisplayDialog(
                    "Create Scene Catalog",
                    exception.Message,
                    "OK");
            }
        }

        private void DrawSearch()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                _search = EditorGUILayout.TextField(
                    _search ?? string.Empty,
                    EditorStyles.toolbarSearchField,
                    GUILayout.Height(24f));

                if (GUILayout.Button(
                        "Clear",
                        EditorStyles.toolbarButton,
                        GUILayout.Width(54f),
                        GUILayout.Height(24f)))
                {
                    _search = string.Empty;
                    GUI.FocusControl(null);
                }
            }

            EditorGUILayout.Space(5f);
        }

        private static void DrawAuthoringActions(
            SceneCatalog catalog)
        {
            using (new EditorGUILayout.HorizontalScope())
            using (new EditorGUI.DisabledScope(
                       EditorApplication
                           .isPlayingOrWillChangePlaymode))
            {
                if (GUILayout.Button(
                        "Create Scene",
                        GUILayout.Height(32f)))
                {
                    SceneAuthoringWizard.OpenCreate(
                        catalog);
                }

                if (GUILayout.Button(
                        "Register Existing",
                        GUILayout.Height(32f)))
                {
                    SceneAuthoringWizard.OpenRegister(
                        catalog);
                }
            }

            EditorGUILayout.Space(5f);
        }

        private static void DrawValidation(SceneCatalog catalog)
        {
            try
            {
                catalog.Validate();

                for (int index = 0;
                     index < catalog.Scenes.Count;
                     index++)
                {
                    if (!SceneCatalogEditorUtility.TryResolveScene(
                            catalog.Scenes[index],
                            out SceneAsset _,
                            out string _,
                            out string _,
                            out string error))
                    {
                        throw new InvalidOperationException(error);
                    }
                }

                EditorGUILayout.HelpBox(
                    $"Catalog valid · {catalog.Scenes.Count} scene(s)",
                    MessageType.None);
            }
            catch (Exception exception)
            {
                EditorGUILayout.HelpBox(
                    exception.Message,
                    MessageType.Error);
            }
        }

        private static void DrawScene(
            SceneCatalog catalog,
            GameScene scene,
            int index)
        {
            using (new EditorGUILayout.VerticalScope(
                       EditorStyles.helpBox))
            {
                if (scene == null)
                {
                    EditorGUILayout.HelpBox(
                        $"Entry {index} is null.",
                        MessageType.Error);
                    return;
                }

                EditorGUILayout.LabelField(
                    $"{scene.Id}  {(scene.Persistent ? "[Persistent]" : string.Empty)}",
                    EditorStyles.boldLabel);
                EditorGUILayout.LabelField(
                    "Address",
                    scene.Address);

                bool resolved =
                    SceneCatalogEditorUtility.TryResolveScene(
                        scene,
                        out SceneAsset sceneAsset,
                        out string scenePath,
                        out string groupName,
                        out string error);

                if (resolved)
                {
                    EditorGUILayout.ObjectField(
                        "Scene Asset",
                        sceneAsset,
                        typeof(SceneAsset),
                        false);
                    EditorGUILayout.LabelField(
                        "Addressable Group",
                        groupName);
                    EditorGUILayout.LabelField(
                        "Path",
                        scenePath,
                        EditorStyles.miniLabel);
                }
                else
                {
                    EditorGUILayout.HelpBox(error, MessageType.Error);

                    using (new EditorGUI.DisabledScope(
                               EditorApplication
                                   .isPlayingOrWillChangePlaymode))
                    {
                        if (GUILayout.Button(
                                "Repair Setup...",
                                GUILayout.Height(28f)))
                        {
                            SceneAuthoringWizard.OpenRepair(
                                catalog,
                                scene);
                        }
                    }
                }

                using (new EditorGUILayout.HorizontalScope())
                {
                    GUI.enabled = resolved &&
                                  !EditorApplication.isPlayingOrWillChangePlaymode;

                    if (GUILayout.Button("Open", GUILayout.Height(28f)))
                    {
                        SceneCatalogEditorUtility.OpenScene(scene);
                    }

                    if (GUILayout.Button(
                            "Play via Bootstrap",
                            GUILayout.Height(28f)))
                    {
                        SceneCatalogPlayModeCoordinator.Play(scene);
                    }

                    GUI.enabled = resolved;
                    if (GUILayout.Button(
                            "Ping",
                            GUILayout.Width(72f),
                            GUILayout.Height(28f)))
                    {
                        EditorGUIUtility.PingObject(sceneAsset);
                    }

                    GUI.enabled = true;
                }
            }
        }

        private bool MatchesSearch(GameScene scene)
        {
            if (string.IsNullOrWhiteSpace(_search))
            {
                return true;
            }

            if (scene == null)
            {
                return false;
            }

            string query = _search.Trim();
            return scene.Id.IndexOf(
                       query,
                       StringComparison.OrdinalIgnoreCase) >= 0 ||
                   scene.Address.IndexOf(
                       query,
                       StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }

    [CustomEditor(typeof(SceneCatalog))]
    internal sealed class SceneCatalogInspector : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            DrawDefaultInspector();
            serializedObject.ApplyModifiedProperties();

            EditorGUILayout.Space(8f);
            if (GUILayout.Button(
                    "Open Scene Catalog",
                    GUILayout.Height(32f)))
            {
                SceneCatalogWindow.Open();
            }

            SceneCatalog catalog = (SceneCatalog)target;
            try
            {
                catalog.Validate();
                EditorGUILayout.HelpBox(
                    "Catalog runtime data is valid.",
                    MessageType.Info);
            }
            catch (Exception exception)
            {
                EditorGUILayout.HelpBox(
                    exception.Message,
                    MessageType.Error);
            }
        }
    }

    [CustomEditor(typeof(GameScene))]
    internal sealed class GameSceneInspector : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            DrawDefaultInspector();
            serializedObject.ApplyModifiedProperties();

            GameScene scene = (GameScene)target;
            bool resolved =
                SceneCatalogEditorUtility.TryResolveScene(
                    scene,
                    out SceneAsset sceneAsset,
                    out string scenePath,
                    out string groupName,
                    out string error);

            EditorGUILayout.Space(8f);
            if (resolved)
            {
                EditorGUILayout.HelpBox(
                    $"{groupName} · {scenePath}",
                    MessageType.Info);
            }
            else
            {
                EditorGUILayout.HelpBox(error, MessageType.Error);
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                GUI.enabled = resolved &&
                              !EditorApplication.isPlayingOrWillChangePlaymode;
                if (GUILayout.Button("Open Scene", GUILayout.Height(30f)))
                {
                    SceneCatalogEditorUtility.OpenScene(scene);
                }

                if (GUILayout.Button(
                        "Play via Bootstrap",
                        GUILayout.Height(30f)))
                {
                    SceneCatalogPlayModeCoordinator.Play(scene);
                }

                GUI.enabled = resolved;
                if (GUILayout.Button(
                        "Ping",
                        GUILayout.Width(58f),
                        GUILayout.Height(30f)))
                {
                    EditorGUIUtility.PingObject(sceneAsset);
                }

                GUI.enabled = true;
            }
        }
    }
}
