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
    internal static class SceneCatalogPlayModeCoordinator
    {
        private const string EnabledPreference =
            "UnityArchitect.SceneCatalog.PlayThroughBootstrap";
        private const string OverrideSession =
            "UnityArchitect.SceneCatalog.OverrideActive";
        private const string PreviousStartSceneSession =
            "UnityArchitect.SceneCatalog.PreviousStartScene";

        /// <summary>
        /// SessionState flag that keeps Play on the open scene for this Editor session: a test that enters Play Mode
        /// on an empty scene to start the application itself sets it, and erases it when done.
        /// </summary>
        internal const string SuspendedSession = "UnityArchitect.SceneCatalog.Suspended";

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
            Menu.SetChecked("Tools/Unity Architect/Scenes/Play Catalog Scenes Through Bootstrap", Enabled);
            return true;
        }

        public static void Play(GameScene scene)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                return;
            }

            if (OpenOrKeepCurrent(scene))
            {
                PlayThroughBootstrap();
            }
        }

        internal static void PlayThroughBootstrap()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                return;
            }

            // Unity refuses Play here, and the start scene set for it would stay for the next Play.
            if (EditorUtility.scriptCompilationFailed)
            {
                Debug.LogError("Fix the compiler errors before playing through Bootstrap.");
                return;
            }

            if (TryApplyBootstrapOverride(true))
            {
                EditorApplication.EnterPlaymode();
            }
        }

        private static void OnPlayModeChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.ExitingEditMode && Enabled &&
                !SessionState.GetBool(SuspendedSession, false))
            {
                string activePath =
                    SceneManager.GetActiveScene().path;
                if (ShouldPlayThroughBootstrap(activePath,
                        SceneCatalogEditorUtility.IsCatalogScenePath(activePath)))
                {
                    TryApplyBootstrapOverride(false);
                }
            }
            else if (state == PlayModeStateChange.EnteredEditMode)
            {
                RestorePreviousStartScene();
            }
        }

        // A read-only package scene cannot be opened, and Bootstrap starts the game the same way either way, so
        // the current scenes stay open after saving.
        private static bool OpenOrKeepCurrent(GameScene scene)
        {
            if (SceneCatalogEditorUtility.TryResolveScene(scene, out SceneAsset _, out string path, out string _,
                    out string _) && SceneCatalogEditorUtility.IsReadOnlyScene(path))
            {
                return EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo();
            }

            return SceneCatalogEditorUtility.OpenScene(scene);
        }

        /// <summary>
        /// Only a scene the game runs with (its catalog's and its feature sets') plays through Bootstrap. Any other
        /// scene, saved or not, plays on its own, so a test scene stays a test scene.
        /// </summary>
        internal static bool ShouldPlayThroughBootstrap(string activeScenePath, bool isCatalogScene)
        {
            return isCatalogScene && !string.IsNullOrEmpty(activeScenePath);
        }

        internal static bool TryApplyBootstrapOverride(bool showDialog)
        {
            SceneAsset bootstrap =
                SceneCatalogEditorUtility.FindBootstrapScene(out string bootstrapPath);
            if (bootstrap == null)
            {
                const string message =
                    "An enabled Bootstrap scene was not found in Build Settings.";
                if (showDialog)
                {
                    EditorUtility.DisplayDialog("Play Through Bootstrap", message, "OK");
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
                $"Playing through Bootstrap: {bootstrapPath}");
            return true;
        }

        internal static void RestorePreviousStartScene()
        {
            if (!SessionState.GetBool(OverrideSession, false))
            {
                return;
            }

            string previousPath =
                SessionState.GetString(PreviousStartSceneSession, string.Empty);
            EditorSceneManager.playModeStartScene =
                string.IsNullOrEmpty(previousPath)
                    ? null
                    : AssetDatabase.LoadAssetAtPath<SceneAsset>(previousPath);

            SessionState.EraseBool(OverrideSession);
            SessionState.EraseString(PreviousStartSceneSession);
        }
    }
}
