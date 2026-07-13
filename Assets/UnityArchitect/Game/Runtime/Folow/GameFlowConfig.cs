using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Flow
{
    [CreateAssetMenu(
        fileName = "GameFlowConfig",
        menuName = "Unity Architect/Game Flow/Game Flow Config")]
    public sealed class GameFlowConfig :
        ScriptableObject
    {
        [SerializeField]
        private string splashSceneId;

        [SerializeField]
        private string splashSceneAsset;

        [SerializeField]
        private string loadingSceneId;

        [SerializeField]
        private string loadingSceneAsset;

        [SerializeField]
        private string menuSceneId;

        [SerializeField]
        private string menuSceneAsset;

        [SerializeField]
        private string persistentSceneId;

        [SerializeField]
        private string persistentSceneAsset;

        public string SplashSceneId => splashSceneId;
        public string SplashSceneAsset => splashSceneAsset;
        public string LoadingSceneId => loadingSceneId;
        public string LoadingSceneAsset => loadingSceneAsset;
        public string MenuSceneId => menuSceneId;
        public string MenuSceneAsset => menuSceneAsset;
        public string PersistentSceneId => persistentSceneId;
        public string PersistentSceneAsset => persistentSceneAsset;

        public void Validate()
        {
            ValidateSceneId(splashSceneId, nameof(splashSceneId));
            ValidateSceneId(loadingSceneId, nameof(loadingSceneId));
            ValidateSceneId(menuSceneId, nameof(menuSceneId));
            ValidateSceneId(persistentSceneId, nameof(persistentSceneId));

            ValidateSceneAsset(
                splashSceneAsset,
                nameof(splashSceneAsset));

            ValidateSceneAsset(
                loadingSceneAsset,
                nameof(loadingSceneAsset));

            ValidateSceneAsset(
                menuSceneAsset,
                nameof(menuSceneAsset));

            ValidateSceneAsset(
                persistentSceneAsset,
                nameof(persistentSceneAsset));

            HashSet<string> sceneIds =
                new HashSet<string>(StringComparer.Ordinal)
                {
                    splashSceneId,
                    loadingSceneId,
                    menuSceneId,
                    persistentSceneId
                };

            if (sceneIds.Count != 4)
            {
                throw new InvalidOperationException(
                    "Splash, loading, menu, and persistent scene ids must be unique.");
            }
        }

        private static void ValidateSceneId(
            string sceneId,
            string fieldName)
        {
            if (string.IsNullOrWhiteSpace(sceneId))
            {
                throw new InvalidOperationException(
                    $"Scene id '{fieldName}' is not configured.");
            }

            if (!string.Equals(
                    sceneId,
                    sceneId.Trim(),
                    StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    $"Scene id '{fieldName}' cannot contain leading or trailing whitespace.");
            }
        }

        private static void ValidateSceneAsset(
            string sceneAsset,
            string fieldName)
        {
            if (string.IsNullOrWhiteSpace(sceneAsset))
            {
                throw new InvalidOperationException(
                    $"Addressable scene key '{fieldName}' is not configured.");
            }

            if (!string.Equals(
                    sceneAsset,
                    sceneAsset.Trim(),
                    StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    $"Addressable scene key '{fieldName}' cannot contain leading or trailing whitespace.");
            }
        }
    }
}
