using System;
using System.Collections.Generic;

namespace Game.Flow
{
    public sealed class GameSceneMap
    {
        public string SplashSceneId { get; }
        public string LoadingSceneId { get; }
        public string MenuSceneId { get; }
        public string PersistentSceneId { get; }

        public GameSceneMap(
            string splashSceneId,
            string loadingSceneId,
            string menuSceneId,
            string persistentSceneId)
        {
            SplashSceneId = ValidateSceneId(
                splashSceneId,
                nameof(splashSceneId));

            LoadingSceneId = ValidateSceneId(
                loadingSceneId,
                nameof(loadingSceneId));

            MenuSceneId = ValidateSceneId(
                menuSceneId,
                nameof(menuSceneId));

            PersistentSceneId = ValidateSceneId(
                persistentSceneId,
                nameof(persistentSceneId));

            HashSet<string> sceneIds =
                new HashSet<string>(StringComparer.Ordinal)
                {
                    SplashSceneId,
                    LoadingSceneId,
                    MenuSceneId,
                    PersistentSceneId
                };

            if (sceneIds.Count != 4)
            {
                throw new InvalidOperationException(
                    "Splash, loading, menu, and persistent scene ids must be unique.");
            }
        }

        private static string ValidateSceneId(
            string sceneId,
            string fieldName)
        {
            if (string.IsNullOrWhiteSpace(sceneId))
            {
                throw new ArgumentException(
                    $"Scene id '{fieldName}' is not configured.",
                    fieldName);
            }

            if (!string.Equals(
                    sceneId,
                    sceneId.Trim(),
                    StringComparison.Ordinal))
            {
                throw new ArgumentException(
                    $"Scene id '{fieldName}' cannot contain leading or trailing whitespace.",
                    fieldName);
            }

            return sceneId;
        }
    }
}
