using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Bootstrap;

namespace Game.Editor
{
    [InitializeOnLoad]
    internal static class BootstrapCompositionValidator
    {
        static BootstrapCompositionValidator()
        {
            EditorApplication.playModeStateChanged +=
                OnPlayModeStateChanged;
        }

        [MenuItem(
            "Tools/Unity Architect/Validate Bootstrap Composition")]
        private static void ValidateFromMenu()
        {
            try
            {
                ValidateLoadedBootstraps(true);

                Debug.Log(
                    "Unity application composition is valid.");
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
            }
        }

        private static void OnPlayModeStateChanged(
            PlayModeStateChange state)
        {
            if (state != PlayModeStateChange.ExitingEditMode)
            {
                return;
            }

            try
            {
                ValidateLoadedBootstraps(false);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                EditorApplication.isPlaying = false;
            }
        }

        private static void ValidateLoadedBootstraps(
            bool requireBootstrap)
        {
            UnityApplicationBootstrap[] candidates =
                UnityEngine.Object.FindObjectsByType<
                    UnityApplicationBootstrap>(
                        FindObjectsInactive.Include,
                        FindObjectsSortMode.None);

            List<UnityApplicationBootstrap> bootstraps =
                new List<UnityApplicationBootstrap>();

            for (int index = 0;
                 index < candidates.Length;
                 index++)
            {
                UnityApplicationBootstrap candidate =
                    candidates[index];

                if (candidate == null ||
                    !candidate.gameObject.scene.IsValid() ||
                    !candidate.gameObject.scene.isLoaded ||
                    EditorSceneManager.IsPreviewScene(
                        candidate.gameObject.scene))
                {
                    continue;
                }

                bootstraps.Add(candidate);
            }

            if (bootstraps.Count == 0)
            {
                if (requireBootstrap)
                {
                    throw new InvalidOperationException(
                        "No UnityApplicationBootstrap exists in the loaded scenes.");
                }

                return;
            }

            if (bootstraps.Count > 1)
            {
                throw new InvalidOperationException(
                    "More than one UnityApplicationBootstrap exists in the loaded scenes.");
            }

            bootstraps[0].ValidateComposition();
        }
    }
}
