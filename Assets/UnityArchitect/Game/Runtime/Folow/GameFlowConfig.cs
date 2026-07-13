using System;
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
        private string loadingSceneId;

        [SerializeField]
        private string menuSceneId;

        [SerializeField]
        private string persistentSceneId;

        public string SplashSceneId => splashSceneId;
        public string LoadingSceneId => loadingSceneId;
        public string MenuSceneId => menuSceneId;
        public string PersistentSceneId => persistentSceneId;

        public void Validate()
        {
            ValidateSceneId(splashSceneId, nameof(splashSceneId));
            ValidateSceneId(loadingSceneId, nameof(loadingSceneId));
            ValidateSceneId(menuSceneId, nameof(menuSceneId));
            ValidateSceneId(persistentSceneId, nameof(persistentSceneId));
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
        }
    }
}