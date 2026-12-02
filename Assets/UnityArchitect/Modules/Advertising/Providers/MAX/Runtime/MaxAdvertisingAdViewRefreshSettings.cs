using System;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Advertising.MAX
{
    [Serializable]
    public sealed class MaxAdvertisingAdViewRefreshSettings
    {
        public const float MinimumIntervalSeconds = 10f;
        public const float MaximumIntervalSeconds = 120f;

        [SerializeField]
        private MaxAdvertisingAdViewRefreshMode mode =
            MaxAdvertisingAdViewRefreshMode.ProviderDefault;

        [Range(MinimumIntervalSeconds, MaximumIntervalSeconds)]
        [SerializeField]
        private float customIntervalSeconds = 30f;

        public MaxAdvertisingAdViewRefreshMode Mode => mode;
        public float CustomIntervalSeconds => customIntervalSeconds;

        public void Validate(string placementKey)
        {
            if (!Enum.IsDefined(typeof(MaxAdvertisingAdViewRefreshMode), mode))
            {
                throw new InvalidOperationException(
                    $"MAX placement '{placementKey}' has an unsupported ad view refresh mode.");
            }

            if (mode == MaxAdvertisingAdViewRefreshMode.CustomInterval &&
                (float.IsNaN(customIntervalSeconds) ||
                 float.IsInfinity(customIntervalSeconds) ||
                 customIntervalSeconds < MinimumIntervalSeconds ||
                 customIntervalSeconds > MaximumIntervalSeconds))
            {
                throw new InvalidOperationException(
                    $"MAX placement '{placementKey}' custom refresh interval must be between " +
                    $"{MinimumIntervalSeconds:0} and {MaximumIntervalSeconds:0} seconds.");
            }
        }
    }
}
