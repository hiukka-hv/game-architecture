using System;
using Game.ApplicationRouting;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Input;
using UnityArchitect.Platforms.Unity.Resource;
using UnityArchitect.Platforms.Unity.UINavigation;

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("UnityArchitect.Game.Template.Tests")]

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

        [Header("Modes")]
        [SerializeField]
        [Tooltip("The modes this game offers. Empty runs every level with the rule-free default mode.")]
        private LevelModeCatalog modeCatalog;

        [Header("Addressable Content")]
        [SerializeField]
        [ResourceAddress(typeof(GameObject), "gameplay/levels/")]
        private string levelAddress;

        [Header("Presentation")]
        [SerializeField]
        [PopupRoute]
        private string pausePopupRoute = "gameplay.pause";

        [SerializeField]
        [PopupRoute]
        [Tooltip("The result popup for modes without their own win or lose popup route.")]
        private string levelResultPopupRoute = "gameplay.level-result";

        [Header("Input")]
        [SerializeField]
        [InputMapId]
        private string gameplayInputMapId = "Gameplay";

        [SerializeField]
        [InputActionId(nameof(gameplayInputMapId))]
        private string returnToMenuActionId = "ReturnToMenu";

        public ApplicationRoute Route => route;
        public ApplicationRoute ReturnRoute => returnRoute;
        public LevelModeCatalog ModeCatalog => modeCatalog;
        public string LevelAddress => levelAddress;
        public string PausePopupRoute => pausePopupRoute;
        public string LevelResultPopupRoute => levelResultPopupRoute;
        public string GameplayInputMapId => gameplayInputMapId;
        public string ReturnToMenuActionId => returnToMenuActionId;

        public void Validate()
        {
            RequireRoute(route, nameof(route));
            RequireRoute(returnRoute, nameof(returnRoute));

            ValidateValue(levelAddress, nameof(levelAddress));
            ValidateValue(gameplayInputMapId, nameof(gameplayInputMapId));
            ValidateValue(returnToMenuActionId, nameof(returnToMenuActionId));
            ValidateValue(pausePopupRoute, nameof(pausePopupRoute));
            ValidateValue(levelResultPopupRoute, nameof(levelResultPopupRoute));

            if (string.Equals(pausePopupRoute, levelResultPopupRoute, StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    "Gameplay pause and level result popup routes must be distinct.");
            }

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
