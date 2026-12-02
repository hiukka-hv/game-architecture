using System;
using Game.Loading;
using Game.Splash;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityArchitect.Platforms.Unity.EditorUi;
using UnityArchitect.Platforms.Unity.Transition;

namespace Game.Editor
{
    public sealed partial class StartupSettingsWindow
    {
        private void ApplyVisualHandoff()
        {
            if (!SettingsEditorUtility.CanEdit)
            {
                return;
            }
            Scene scene = default;
            bool openedTemporarily = false;

            try
            {
                scene = OpenBootstrapScene(
                    out openedTemporarily);

                if (!openedTemporarily && scene.isDirty)
                {
                    throw new InvalidOperationException(
                        "Bootstrap scene has unsaved changes. Save or revert " +
                        "them before applying the startup background.");
                }

                WriteOverlayColor(scene);
                _status =
                    "Unity Splash and Bootstrap overlay now use the same " +
                    "startup background color.";
                _statusType = MessageType.Info;
            }
            catch (Exception exception)
            {
                _status = exception.Message;
                _statusType = MessageType.Error;
            }
            finally
            {
                CloseIfTemporary(scene, openedTemporarily);
            }
        }

        private void WriteOverlayColor(Scene scene)
        {
            Image overlay =
                FindRequiredTransitionOverlay(scene);

            Undo.RecordObject(
                overlay,
                "Apply Seamless Startup Background");
            overlay.color = _startupBackgroundColor;
            EditorUtility.SetDirty(overlay);
            EditorSceneManager.MarkSceneDirty(scene);

            if (!EditorSceneManager.SaveScene(scene))
            {
                throw new InvalidOperationException(
                    "Unity could not save the Bootstrap scene.");
            }

            PlayerSettings.SplashScreen.backgroundColor =
                _startupBackgroundColor;
            AssetDatabase.SaveAssets();
        }

        private static void CloseIfTemporary(Scene scene, bool openedTemporarily)
        {
            if (openedTemporarily && scene.IsValid())
            {
                EditorSceneManager.CloseScene(scene, true);
            }
        }

        private Color ReadTransitionOverlayColor()
        {
            Scene scene = default;
            bool openedTemporarily = false;

            try
            {
                scene = OpenBootstrapScene(
                    out openedTemporarily);
                return FindRequiredTransitionOverlay(scene).color;
            }
            finally
            {
                CloseIfTemporary(scene, openedTemporarily);
            }
        }

        private Scene OpenBootstrapScene(
            out bool openedTemporarily)
        {
            string path = ResolveBootstrapScenePath();
            Scene scene = SceneManager.GetSceneByPath(path);
            if (scene.IsValid() && scene.isLoaded)
            {
                openedTemporarily = false;
                return scene;
            }

            openedTemporarily = true;
            return EditorSceneManager.OpenScene(
                path,
                OpenSceneMode.Additive);
        }

        private void SelectBootstrapScene(SceneAsset scene)
        {
            if (!SettingsEditorUtility.CanEdit || bootstrapScene == scene)
            {
                return;
            }

            Undo.RecordObject(this, "Select Startup Bootstrap Scene");
            bootstrapScene = scene;
            SetPendingStatus();
        }

        private string ResolveBootstrapScenePath()
        {
            if (bootstrapScene == null)
            {
                throw new InvalidOperationException(
                    "Bootstrap Scene is not assigned or its asset is missing. Select the intended scene.");
            }

            string path = AssetDatabase.GetAssetPath(bootstrapScene);
            if (string.IsNullOrEmpty(path) ||
                AssetDatabase.LoadAssetAtPath<SceneAsset>(path) != bootstrapScene)
            {
                throw new InvalidOperationException("The selected Bootstrap Scene is not a saved scene asset.");
            }

            return path;
        }

        private static Image FindRequiredTransitionOverlay(
            Scene scene)
        {
            UnityCanvasGroupFadeTransitionVisual transitionVisual = null;

            GameObject[] roots = scene.GetRootGameObjects();
            for (int rootIndex = 0;
                 rootIndex < roots.Length;
                 rootIndex++)
            {
                UnityCanvasGroupFadeTransitionVisual[] visuals =
                    roots[rootIndex]
                        .GetComponentsInChildren<
                            UnityCanvasGroupFadeTransitionVisual>(true);

                for (int visualIndex = 0;
                     visualIndex < visuals.Length;
                     visualIndex++)
                {
                    if (transitionVisual != null)
                    {
                        throw new InvalidOperationException(
                            "Bootstrap scene contains more than one " +
                            "UnityCanvasGroupFadeTransitionVisual.");
                    }

                    transitionVisual = visuals[visualIndex];
                }
            }

            if (transitionVisual == null)
            {
                throw new InvalidOperationException(
                    "Bootstrap scene does not contain a " +
                    "UnityCanvasGroupFadeTransitionVisual.");
            }

            Image[] overlays =
                transitionVisual.GetComponentsInChildren<Image>(true);

            if (overlays.Length != 1)
            {
                throw new InvalidOperationException(
                    "UnityCanvasGroupFadeTransitionVisual must contain " +
                    "exactly one Image used as its opaque overlay.");
            }

            return overlays[0];
        }

        private static bool ColorsApproximatelyEqual(
            Color left,
            Color right)
        {
            return Mathf.Approximately(left.r, right.r) &&
                   Mathf.Approximately(left.g, right.g) &&
                   Mathf.Approximately(left.b, right.b) &&
                   Mathf.Approximately(left.a, right.a);
        }
    }
}
