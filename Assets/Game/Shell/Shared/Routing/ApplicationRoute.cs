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
        [Tooltip(
            "Stable lowercase slash-path identifier, for example " +
            "'menu', 'gameplay', or 'mode/puzzle'. Do not change it after " +
            "shipping without a migration plan.")]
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
            ValidateId();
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

        private void ValidateId()
        {
            bool hasSegmentCharacter = false;
            bool previousWasHyphen = false;

            for (int index = 0; index < id.Length; index++)
            {
                char character = id[index];
                bool isLowercaseLetter =
                    character >= 'a' && character <= 'z';
                bool isDigit = character >= '0' && character <= '9';

                if (isLowercaseLetter || isDigit)
                {
                    hasSegmentCharacter = true;
                    previousWasHyphen = false;
                    continue;
                }

                if (character == '-' &&
                    hasSegmentCharacter &&
                    !previousWasHyphen)
                {
                    previousWasHyphen = true;
                    continue;
                }

                if (character == '/' &&
                    hasSegmentCharacter &&
                    !previousWasHyphen)
                {
                    hasSegmentCharacter = false;
                    continue;
                }

                ThrowInvalidId();
            }

            if (!hasSegmentCharacter || previousWasHyphen)
            {
                ThrowInvalidId();
            }
        }

        private void ThrowInvalidId()
        {
            throw new InvalidOperationException(
                $"Application route '{name}' id '{id}' must be a stable " +
                "lowercase slash path whose segments contain letters, " +
                "digits, or single internal hyphens, for example " +
                "'menu' or 'mode/puzzle-daily'.");
        }
    }
}
