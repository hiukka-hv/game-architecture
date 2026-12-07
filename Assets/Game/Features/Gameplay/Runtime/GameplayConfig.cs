using System;
using System.Collections.Generic;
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

        [SerializeField]
        [ResourceAddress(typeof(GameplayContent), "gameplay/")]
        [Tooltip("The route-only gameplay data, loaded when gameplay opens and released when it closes.")]
        private string contentAddress = "gameplay/content";

        [Header("Presentation")]
        [SerializeField]
        [PopupRoute]
        private string pausePopupRoute = "gameplay.pause";

        [SerializeField]
        [PopupRoute]
        private string winPopupRoute = "gameplay.win";

        [SerializeField]
        [PopupRoute]
        private string losePopupRoute = "gameplay.lose";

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
        public string ContentAddress => contentAddress;
        public string PausePopupRoute => pausePopupRoute;
        public string WinPopupRoute => winPopupRoute;

        public string LosePopupRoute => losePopupRoute;

        public string LevelResultPopupRoute => levelResultPopupRoute;
        public string GameplayInputMapId => gameplayInputMapId;
        public string ReturnToMenuActionId => returnToMenuActionId;

        public void Validate()
        {
            RequireRoute(route, nameof(route));
            RequireRoute(returnRoute, nameof(returnRoute));

            ValidateValue(levelAddress, nameof(levelAddress));
            ValidateValue(contentAddress, nameof(contentAddress));
            ValidateValue(gameplayInputMapId, nameof(gameplayInputMapId));
            ValidateValue(returnToMenuActionId, nameof(returnToMenuActionId));
            ValidateValue(pausePopupRoute, nameof(pausePopupRoute));
            ValidateValue(winPopupRoute, nameof(winPopupRoute));
            ValidateValue(losePopupRoute, nameof(losePopupRoute));
            ValidateValue(levelResultPopupRoute, nameof(levelResultPopupRoute));

            var popupRoutes = new HashSet<string>(StringComparer.Ordinal)
            {
                pausePopupRoute, winPopupRoute, losePopupRoute, levelResultPopupRoute,
            };
            if (popupRoutes.Count != 4)
            {
                throw new InvalidOperationException(
                    "Gameplay pause, win, lose and level result popup routes must be distinct.");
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
