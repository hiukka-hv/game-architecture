using System;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Localization;
using UnityArchitect.Platforms.Unity.Scene;

namespace Game.ApplicationRouting
{
    [CreateAssetMenu(
        fileName = "ApplicationRoute",
        menuName = "Unity Architect/Application Routing/Route")]
    public sealed class ApplicationRoute : ScriptableObject
    {
        [SerializeField]
        private string id;

        [SerializeField]
        private GameScene scene;

        [SerializeField]
        [LocalizationKey]
        private string loadingMessageKey;

        [SerializeField]
        private ApplicationRouteRetention retention =
            ApplicationRouteRetention.ReleaseOnExit;

        public string Id => id;

        public GameScene Scene => scene;

        public string LoadingMessageKey => loadingMessageKey;

        public ApplicationRouteRetention Retention => retention;

        public void Validate()
        {
            ValidateTrimmed(id, nameof(id));
            ValidateTrimmed(
                loadingMessageKey,
                nameof(loadingMessageKey));

            if (scene == null)
            {
                throw new InvalidOperationException(
                    $"Application route '{name}' has no scene.");
            }

            scene.Validate();

            if (!Enum.IsDefined(
                    typeof(ApplicationRouteRetention),
                    retention))
            {
                throw new InvalidOperationException(
                    $"Application route '{name}' has unsupported retention " +
                    $"'{retention}'.");
            }
        }

        private void ValidateTrimmed(
            string value,
            string fieldName)
        {
            if (string.IsNullOrWhiteSpace(value) ||
                !string.Equals(
                    value,
                    value.Trim(),
                    StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    $"Application route '{name}' field '{fieldName}' must " +
                    "contain a trimmed value.");
            }
        }
    }
}
