using System;
using UnityEngine;
using UnityScene = UnityEngine.SceneManagement.Scene;

namespace UnityArchitect.Platforms.Unity.Scene
{
    // Locating the scene root and checking the Unity scene the operation owns.
    internal sealed partial class UnitySceneOperation
    {
        // Static so the lookup can be tested against any loaded scene without an Addressables handle.
        internal static ISceneRoot FindRequiredSceneRoot(UnityScene scene, string sceneId)
        {
            ISceneRoot result = null;

            foreach (GameObject rootObject in scene.GetRootGameObjects())
            {
                foreach (ISceneRoot sceneRoot in rootObject.GetComponentsInChildren<ISceneRoot>(true))
                {
                    if (result != null)
                    {
                        throw new InvalidOperationException($"Scene '{sceneId}' contains more than one ISceneRoot.");
                    }

                    result = sceneRoot;
                }
            }

            if (result == null)
            {
                throw new InvalidOperationException($"Scene '{sceneId}' does not contain an ISceneRoot.");
            }

            return result;
        }

        private void ValidateScene()
        {
            UnityScene scene =
                _sceneInstance.Scene;

            if (!scene.IsValid())
            {
                throw new InvalidOperationException(
                    $"Unity scene for id '{SceneId}' is invalid.");
            }

            if (!scene.isLoaded)
            {
                throw new InvalidOperationException(
                    $"Unity scene for id '{SceneId}' is not loaded.");
            }
        }
    }
}
