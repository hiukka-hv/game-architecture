using System;
using UnityEngine;
using Game.Gameplay;

namespace Game.Mission
{
    /// <summary>Bounds retries when another progress commit makes a mission draft stale.</summary>
    [Serializable]
    public sealed class MissionCommitRetryConfig
    {
        private const int DefaultMaxAttempts = 8;

        [SerializeField, Tooltip("Maximum commit attempts, including the initial attempt. Must be positive.")]
        private int maxAttempts = DefaultMaxAttempts;

        public MissionCommitRetryConfig(int maxAttempts = DefaultMaxAttempts)
        {
            this.maxAttempts = maxAttempts;
            Validate();
        }

        public int MaxAttempts
        {
            get
            {
                if (maxAttempts <= 0)
                {
                    throw new ArgumentOutOfRangeException(nameof(maxAttempts),
                        "Mission commit attempts must be positive.");
                }
                return maxAttempts;
            }
        }

        public void Validate() => _ = MaxAttempts;
    }
}
