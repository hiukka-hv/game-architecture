using System;
using UnityArchitect.Platforms.Unity.Advertising;
using UnityArchitect.Platforms.Unity.Input;
using UnityArchitect.Platforms.Unity.Resource;
using UnityArchitect.Platforms.Unity.UINavigation;
using UnityArchitect.Systems.Advertising;
using UnityEngine;
using Game.Gameplay;

namespace Game.Mission
{
    /// <summary>
    /// Settings of the sample mission mode: player, mission rules, movement input, result popups and rewarded ad.
    /// Gameplay route content: Addressable, loaded by <see cref="MissionContentLoader"/> when gameplay opens.
    /// </summary>
    [CreateAssetMenu(fileName = "MissionModeConfig", menuName = "Game/Mission/Mission Mode Config")]
    public sealed class MissionModeConfig : ScriptableObject
    {
        [Header("HUD")]
        [SerializeField]
        [ResourceAddress(typeof(GameObject), "ui/mission/")]
        [Tooltip("The timer, objective and joystick, created once per gameplay route and shared by every level.")]
        private string hudAddress = "ui/mission/hud";

        [Header("Player")]
        [SerializeField]
        [ResourceAddress(typeof(GameObject), "gameplay/players/")]
        private string playerAddress;

        [SerializeField]
        [Min(1f)]
        private float playerSpeed = 360f;

        [SerializeField]
        [InputMapId]
        private string inputMapId = "Gameplay";

        [SerializeField]
        [InputActionId(nameof(inputMapId))]
        private string moveActionId = "Move";

        [Header("Mission")]
        [SerializeField]
        private MissionConfig missionConfig;

        [SerializeField]
        private MissionSnapshotEventChannel missionSnapshotChannel;

        [Header("Results")]
        [SerializeField]
        [PopupRoute]
        private string winPopupRoute = "gameplay.win";

        [SerializeField]
        [PopupRoute]
        private string losePopupRoute = "gameplay.lose";

        [Header("Reward")]
        [SerializeField]
        [AdvertisingPlacementId(AdvertisingBehavior.Rewarded)]
        private string rewardedAdPlacementId = "reward";

        [SerializeField]
        [Min(1)]
        private int rewardedAdCoinAmount = 25;

        public string HudAddress => hudAddress;

        public string PlayerAddress => playerAddress;
        public float PlayerSpeed => playerSpeed;
        public string InputMapId => inputMapId;
        public string MoveActionId => moveActionId;
        public MissionConfig MissionConfig => missionConfig;
        public MissionSnapshotEventChannel MissionSnapshotChannel => missionSnapshotChannel;
        public string WinPopupRoute => winPopupRoute;
        public string LosePopupRoute => losePopupRoute;
        public string RewardedAdPlacementId => rewardedAdPlacementId;
        public int RewardedAdCoinAmount => rewardedAdCoinAmount;

        public void Validate()
        {
            Require(hudAddress, nameof(hudAddress));
            Require(playerAddress, nameof(playerAddress));
            Require(inputMapId, nameof(inputMapId));
            Require(moveActionId, nameof(moveActionId));
            Require(winPopupRoute, nameof(winPopupRoute));
            Require(losePopupRoute, nameof(losePopupRoute));
            if (winPopupRoute == losePopupRoute)
            {
                throw new InvalidOperationException("Mission win and lose popup routes must be distinct.");
            }

            if (float.IsNaN(playerSpeed) || float.IsInfinity(playerSpeed) || playerSpeed <= 0f)
            {
                throw new InvalidOperationException("Mission player speed must be finite and greater than zero.");
            }

            if (missionConfig == null)
            {
                throw new InvalidOperationException("Mission mode config has no mission config.");
            }

            if (missionSnapshotChannel == null)
            {
                throw new InvalidOperationException("Mission mode config has no mission snapshot channel.");
            }

            AdvertisingPlacementId.Require(rewardedAdPlacementId, nameof(rewardedAdPlacementId));
            if (rewardedAdCoinAmount <= 0)
            {
                throw new InvalidOperationException("Mission rewarded-ad coin amount must be greater than zero.");
            }

            missionConfig.Validate();
        }

        private static void Require(string value, string fieldName)
        {
            if (string.IsNullOrWhiteSpace(value) || value != value.Trim())
            {
                throw new InvalidOperationException($"Mission mode field '{fieldName}' must contain a trimmed value.");
            }
        }
    }
}
