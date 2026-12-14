using System;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Advertising.AdMob
{
    [Serializable]
    public sealed class AdMobAdvertisingRetrySettings
    {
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
            if (maximumRetryAttempts < 0 ||
                float.IsNaN(maximumRetryDelaySeconds) ||
                float.IsInfinity(maximumRetryDelaySeconds) ||
                maximumRetryDelaySeconds < 1f)
            {
                throw new InvalidOperationException(
                    $"AdMob placement '{placementKey}' retry settings are invalid.");
            }
        }
    }
}
