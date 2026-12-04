using System;
using UnityArchitect.Platforms.Unity.Advertising;
using UnityArchitect.Platforms.Unity.Input;
using UnityArchitect.Platforms.Unity.Resource;
using UnityArchitect.Systems.Advertising;
using UnityEngine;

namespace Game.Gameplay
{
    /// <summary>Settings of the sample mission mode: player, mission rules, movement input and rewarded ad.</summary>
    [CreateAssetMenu(fileName = "MissionModeConfig", menuName = "Game/Gameplay/Mission Mode Config")]
    public sealed class MissionModeConfig : ScriptableObject
    {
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

        [Header("Reward")]
        [SerializeField]
        [AdvertisingPlacementId(AdvertisingBehavior.Rewarded)]
        private string rewardedAdPlacementId = "reward";

        [SerializeField]
        [Min(1)]
        private int rewardedAdCoinAmount = 25;

        public string PlayerAddress => playerAddress;
        public float PlayerSpeed => playerSpeed;
        public string InputMapId => inputMapId;
        public string MoveActionId => moveActionId;
        public MissionConfig MissionConfig => missionConfig;
        public MissionSnapshotEventChannel MissionSnapshotChannel => missionSnapshotChannel;
        public string RewardedAdPlacementId => rewardedAdPlacementId;
        public int RewardedAdCoinAmount => rewardedAdCoinAmount;

        public void Validate()
        {
            Require(playerAddress, nameof(playerAddress));
            Require(inputMapId, nameof(inputMapId));
            Require(moveActionId, nameof(moveActionId));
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
