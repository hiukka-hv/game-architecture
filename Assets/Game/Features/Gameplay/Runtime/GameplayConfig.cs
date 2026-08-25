using System;
using Game.ApplicationRouting;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Input;
using UnityArchitect.Platforms.Unity.Resource;

namespace Game.Gameplay
{
    [CreateAssetMenu(
        fileName = "GameplayConfig",
        menuName = "Unity Architect/Gameplay/Gameplay Config")]
    public sealed class GameplayConfig : ScriptableObject
    {
        [Header("Route")]
        [SerializeField]
        private ApplicationRoute route;

        [SerializeField]
        private ApplicationRoute returnRoute;

        [Header("Addressable Content")]
        [SerializeField]
        [ResourceAddress(typeof(GameObject), "gameplay/levels/")]
        private string levelAddress;

        [Header("Input")]
        [SerializeField]
        [InputMapId]
        private string gameplayInputMapId = "Gameplay";

        [SerializeField]
        [InputActionId(nameof(gameplayInputMapId))]
        private string returnToMenuActionId = "ReturnToMenu";

        public ApplicationRoute Route => route;
        public ApplicationRoute ReturnRoute => returnRoute;
        public string LevelAddress => levelAddress;
        public string GameplayInputMapId => gameplayInputMapId;
        public string ReturnToMenuActionId => returnToMenuActionId;

        public void Validate()
        {
            RequireRoute(route, nameof(route));
            RequireRoute(returnRoute, nameof(returnRoute));

            ValidateValue(levelAddress, nameof(levelAddress));
            ValidateValue(gameplayInputMapId, nameof(gameplayInputMapId));
            ValidateValue(returnToMenuActionId, nameof(returnToMenuActionId));

            if (ReferenceEquals(route, returnRoute))
            {
                throw new InvalidOperationException(
                    "Gameplay and return routes must be distinct.");
            }
        }

        private static void RequireRoute(
            ApplicationRoute applicationRoute,
            string fieldName)
        {
            if (applicationRoute == null)
            {
                throw new InvalidOperationException(
                    $"Gameplay route field '{fieldName}' is not assigned.");
            }

            applicationRoute.Validate();
        }

        private static void ValidateValue(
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
                    $"Gameplay field '{fieldName}' must contain a trimmed value.");
            }
        }
    }
}
