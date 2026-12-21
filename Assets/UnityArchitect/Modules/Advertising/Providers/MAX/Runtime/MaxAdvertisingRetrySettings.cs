using System;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Advertising.MAX
{
    [Serializable]
    public sealed class MaxAdvertisingRetrySettings
    {
        [Tooltip("Failed loads retried with a growing delay (1, 2, 4... seconds). After them the placement keeps " +
            "retrying at the maximum delay. 0 turns retries off.")]
        [Min(0)]
        [SerializeField]
        private int maximumRetryAttempts = 6;

        [Min(1f)]
        [SerializeField]
        private float maximumRetryDelaySeconds = 64f;

        public int MaximumRetryAttempts => maximumRetryAttempts;
        public float MaximumRetryDelaySeconds => maximumRetryDelaySeconds;

        public void Validate(string placementKey)
        {
            if (maximumRetryAttempts < 0)
            {
                throw new InvalidOperationException(
                    $"MAX placement '{placementKey}' retry attempts cannot be negative.");
            }

            if (float.IsNaN(maximumRetryDelaySeconds) ||
                float.IsInfinity(maximumRetryDelaySeconds) ||
                maximumRetryDelaySeconds < 1f)
            {
                throw new InvalidOperationException(
                    $"MAX placement '{placementKey}' retry delay must be finite and at least one second.");
            }
        }
    }
}
