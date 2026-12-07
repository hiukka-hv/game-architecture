using System;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Resource;
using Game.Gameplay;

namespace Game.Mission
{
    [CreateAssetMenu(
        fileName = "MissionConfig",
        menuName = "Unity Architect/Gameplay/Mission Config")]
    public sealed class MissionConfig : ScriptableObject
    {
        [Header("Objective")]
        [SerializeField]
        [Min(1)]
        private int targetEnergy = 8;

        [SerializeField]
        [Min(1f)]
        private float durationSeconds = 45f;

        [SerializeField]
        [Min(0f)]
        private float lowTimeWarningSeconds = 10f;

        [SerializeField]
        [Min(1)]
        private int milestoneEnergyInterval = 2;

        [Header("Energy Orbs")]
        [SerializeField]
        [ResourceAddress(typeof(GameObject), "gameplay/orbs/")]
        private string energyOrbAddress = "gameplay/orbs/energy";

        [SerializeField]
        [Min(1)]
        private int activeOrbCount = 3;

        [SerializeField]
        [Min(1)]
        private int maximumRetainedOrbs = 4;

        [SerializeField]
        [Min(0f)]
        private float respawnDelaySeconds = 0.75f;

        [SerializeField]
        [Min(1f)]
        private float collectionRadius = 64f;

        [SerializeField]
        [Min(1f)]
        private float spawnRadius = 180f;

        public int TargetEnergy => targetEnergy;
        public float DurationSeconds => durationSeconds;
        public float LowTimeWarningSeconds => lowTimeWarningSeconds;
        public int MilestoneEnergyInterval => milestoneEnergyInterval;
        public string EnergyOrbAddress => energyOrbAddress;
        public int ActiveOrbCount => activeOrbCount;
        public int MaximumRetainedOrbs => maximumRetainedOrbs;
        public float RespawnDelaySeconds => respawnDelaySeconds;
        public float CollectionRadius => collectionRadius;
        public float SpawnRadius => spawnRadius;

        public void Validate()
        {
            if (targetEnergy <= 0)
            {
                throw new InvalidOperationException(
                    "Mission target energy must be greater than zero.");
            }

            ValidateFinitePositive(durationSeconds, nameof(durationSeconds));
            ValidateFinitePositive(collectionRadius, nameof(collectionRadius));
            ValidateFinitePositive(spawnRadius, nameof(spawnRadius));

            if (float.IsNaN(lowTimeWarningSeconds) ||
                float.IsInfinity(lowTimeWarningSeconds) ||
                lowTimeWarningSeconds < 0f ||
                lowTimeWarningSeconds >= durationSeconds)
            {
                throw new InvalidOperationException(
                    "Mission low-time warning must be finite, non-negative, " +
                    "and less than the mission duration.");
            }

            if (milestoneEnergyInterval <= 0 ||
                milestoneEnergyInterval > targetEnergy)
            {
                throw new InvalidOperationException(
                    "Mission milestone interval must be positive and no " +
                    "greater than the target energy.");
            }

            if (string.IsNullOrWhiteSpace(energyOrbAddress) ||
                energyOrbAddress != energyOrbAddress.Trim())
            {
                throw new InvalidOperationException(
                    "Mission energy-orb address must contain a trimmed value.");
            }

            if (activeOrbCount <= 0)
            {
                throw new InvalidOperationException(
                    "Mission active-orb count must be greater than zero.");
            }

            if (maximumRetainedOrbs < activeOrbCount)
            {
                throw new InvalidOperationException(
                    "Mission retained-orb capacity must cover active orbs.");
            }

            if (float.IsNaN(respawnDelaySeconds) ||
                float.IsInfinity(respawnDelaySeconds) ||
                respawnDelaySeconds < 0f)
            {
                throw new InvalidOperationException(
                    "Mission respawn delay must be finite and non-negative.");
            }
        }

        private static void ValidateFinitePositive(
            float value,
            string fieldName)
        {
            if (float.IsNaN(value) || float.IsInfinity(value) || value <= 0f)
            {
                throw new InvalidOperationException(
                    $"Mission field '{fieldName}' must be finite and positive.");
            }
        }
    }
}
