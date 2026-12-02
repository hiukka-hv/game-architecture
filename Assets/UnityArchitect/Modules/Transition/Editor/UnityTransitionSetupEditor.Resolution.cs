using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using UnityArchitect.Platforms.Unity.EditorUi;

namespace UnityArchitect.Platforms.Unity.Transition.Editor
{
    public sealed partial class UnityTransitionSetupEditor
    {
        private static TransitionConfig ResolveOrCreateConfig()
        {
            string[] configGuids =
                AssetDatabase.FindAssets("t:TransitionConfig");

            if (configGuids.Length == 1)
            {
                return AssetDatabase.LoadAssetAtPath<TransitionConfig>(AssetDatabase.GUIDToAssetPath(configGuids[0]));
            }

            if (configGuids.Length > 1)
            {
                throw new InvalidOperationException(
                    "Multiple TransitionConfig assets exist. Assign the " +
                    "intended asset before creating the remaining setup.");
            }

            string assetPath = EditorUtility.SaveFilePanelInProject(
                "Create Transition Config",
                DefaultConfigName,
                "asset",
                "Choose where to save the Transition configuration.",
                "Assets");

            if (string.IsNullOrEmpty(assetPath))
            {
                return null;
            }

            TransitionConfig config =
                ScriptableObject.CreateInstance<TransitionConfig>();
            AssetDatabase.CreateAsset(config, assetPath);
            Undo.RegisterCreatedObjectUndo(config, "Create Transition Config");
            EditorUtility.SetDirty(config);
            return config;
        }

        private static T FindUniqueInApplicationRoot<T>(UnityTransitionSetup setup, string description)
            where T : Component
        {
            T[] components =
                setup.transform.root.GetComponentsInChildren<T>(true);

            if (components.Length == 0)
            {
                return null;
            }

            if (components.Length > 1)
            {
                throw new InvalidOperationException(
                    $"The application root contains multiple " +
                    $"{description}. Assign the intended component " +
                    "explicitly.");
            }

            return components[0];
        }

        private static UnityTransitionInputBlocker
            ResolveOrCreateInputBlocker(
                UnityTransitionSetup setup,
                UnityTransitionVisual visual,
                TransitionConfig config)
        {
            if (visual is UnityCanvasGroupFadeTransitionVisual fadeVisual)
            {
                if (fadeVisual.CanvasGroup == null)
                {
                    throw new InvalidOperationException(
                        "Assign a CanvasGroup to the Fade Transition " +
                        "Visual before creating its input blocker.");
                }

                UnityTransitionInputBlocker inputBlocker =
                    fadeVisual.GetComponent<
                        UnityTransitionInputBlocker>();

                if (inputBlocker == null)
                {
                    inputBlocker =
                        Undo.AddComponent<
                            UnityTransitionInputBlocker>(fadeVisual.gameObject);
                }

                AssignCanvasGroup(inputBlocker, fadeVisual.CanvasGroup);
                return inputBlocker;
            }

            CreatePresentationCanvas(setup, config, false, out _, out UnityTransitionInputBlocker blocker);
            return blocker;
        }

        private static UnityTransitionVisual
            ResolveOrCreateFadeVisual(UnityTransitionInputBlocker inputBlocker, TransitionConfig config)
        {
            if (inputBlocker.CanvasGroup == null)
            {
                throw new InvalidOperationException(
                    "Assign a CanvasGroup to the Transition Input " +
                    "Blocker before creating the default Fade visual.");
            }

            UnityCanvasGroupFadeTransitionVisual fadeVisual =
                inputBlocker.GetComponent<
                    UnityCanvasGroupFadeTransitionVisual>();

            if (fadeVisual == null)
            {
                fadeVisual =
                    Undo.AddComponent<
                        UnityCanvasGroupFadeTransitionVisual>(inputBlocker.gameObject);
            }

            AssignCanvasGroup(fadeVisual, inputBlocker.CanvasGroup);

            if (config.StartCovered)
            {
                fadeVisual.SetCoveredImmediate();
            }
            else
            {
                fadeVisual.SetRevealedImmediate();
            }

            return fadeVisual;
        }
    }
}
