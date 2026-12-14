using System;

namespace UnityArchitect.Systems.Haptics
{
    /// <summary>Settings for the haptics service.</summary>
    public sealed class HapticsOptions
    {
        public const float DefaultMinimumIntervalSeconds = 0.05f;
        public const float MaximumIntervalSeconds = 10f;

        public bool EnabledByDefault { get; }
        public float MinimumIntervalSeconds { get; }

        public HapticsOptions(bool enabledByDefault = true, float minimumIntervalSeconds = DefaultMinimumIntervalSeconds)
        {
            if (float.IsNaN(minimumIntervalSeconds) ||
                float.IsInfinity(minimumIntervalSeconds) ||
                minimumIntervalSeconds < 0f ||
                minimumIntervalSeconds > MaximumIntervalSeconds)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(minimumIntervalSeconds),
                    minimumIntervalSeconds,
                    $"Haptics minimum interval must be between 0 and " +
                    $"{MaximumIntervalSeconds} seconds.");
            }

            EnabledByDefault = enabledByDefault;
            MinimumIntervalSeconds = minimumIntervalSeconds;
        }
    }
}
