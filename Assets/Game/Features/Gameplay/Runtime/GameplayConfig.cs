using System;
using System.Collections.Generic;
using Game.ApplicationRouting;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Advertising;
using UnityArchitect.Platforms.Unity.Input;
using UnityArchitect.Platforms.Unity.Resource;
using UnityArchitect.Platforms.Unity.UINavigation;
using UnityArchitect.Systems.Advertising;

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
        [ResourceAddress(typeof(GameObject), "gameplay/players/")]
        private string playerAddress;

        [SerializeField]
        [Min(1f)]
        private float playerSpeed = 360f;

        [Header("Mission")]
        [SerializeField]
        private MissionConfig missionConfig;

        [SerializeField]
        private MissionSnapshotEventChannel missionSnapshotChannel;

        [SerializeField]
        [AdvertisingPlacementId(AdvertisingBehavior.Rewarded)]
        private string rewardedAdPlacementId = "reward";

        [SerializeField]
        [Min(1)]
        private int rewardedAdCoinAmount = 25;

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

        [Header("Input")]
        [SerializeField]
        [InputMapId]
        private string gameplayInputMapId = "Gameplay";

        [SerializeField]
        [InputActionId(nameof(gameplayInputMapId))]
        private string moveActionId = "Move";

        [SerializeField]
        [InputActionId(nameof(gameplayInputMapId))]
        private string returnToMenuActionId = "ReturnToMenu";

        public ApplicationRoute Route => route;
        public ApplicationRoute ReturnRoute => returnRoute;
        public LevelModeCatalog ModeCatalog => modeCatalog;
        public string LevelAddress => levelAddress;
        public string PlayerAddress => playerAddress;
        public float PlayerSpeed => playerSpeed;
        public MissionConfig MissionConfig => missionConfig;
        public MissionSnapshotEventChannel MissionSnapshotChannel =>
            missionSnapshotChannel;
        public string RewardedAdPlacementId => rewardedAdPlacementId;
        public int RewardedAdCoinAmount => rewardedAdCoinAmount;
        public string PausePopupRoute => pausePopupRoute;
        public string WinPopupRoute => winPopupRoute;

        public string LosePopupRoute => losePopupRoute;
        public string GameplayInputMapId => gameplayInputMapId;
        public string MoveActionId => moveActionId;
        public string ReturnToMenuActionId => returnToMenuActionId;

        public void Validate()
        {
            RequireRoute(route, nameof(route));
            RequireRoute(returnRoute, nameof(returnRoute));

            ValidateValue(levelAddress, nameof(levelAddress));
            ValidateValue(playerAddress, nameof(playerAddress));
            ValidateValue(gameplayInputMapId, nameof(gameplayInputMapId));
            ValidateValue(moveActionId, nameof(moveActionId));
            ValidateValue(returnToMenuActionId, nameof(returnToMenuActionId));
            ValidateValue(pausePopupRoute, nameof(pausePopupRoute));
            ValidateValue(winPopupRoute, nameof(winPopupRoute));
            ValidateValue(losePopupRoute, nameof(losePopupRoute));

            if (new HashSet<string>(StringComparer.Ordinal) { pausePopupRoute, winPopupRoute, losePopupRoute }.Count != 3)
            {
                throw new InvalidOperationException(
                    "Gameplay pause, win and lose popup routes must be distinct.");
            }

            if (missionConfig == null)
            {
                throw new InvalidOperationException(
                    "Gameplay mission config is not assigned.");
            }

            if (missionSnapshotChannel == null)
            {
                throw new InvalidOperationException(
                    "Gameplay mission snapshot channel is not assigned.");
            }

            AdvertisingPlacementId.Require(
                rewardedAdPlacementId,
                nameof(rewardedAdPlacementId));

            if (rewardedAdCoinAmount <= 0)
            {
                throw new InvalidOperationException(
                    "Gameplay rewarded-ad coin amount must be greater than zero.");
            }

            missionConfig.Validate();

            if (float.IsNaN(playerSpeed) ||
                float.IsInfinity(playerSpeed) ||
                playerSpeed <= 0f)
            {
                throw new InvalidOperationException(
                    "Gameplay player speed must be finite and greater than zero.");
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
