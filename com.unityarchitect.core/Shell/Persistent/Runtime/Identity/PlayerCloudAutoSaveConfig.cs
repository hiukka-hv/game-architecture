using System;
using UnityEngine;

namespace Game.Persistent
{
    [Serializable]
    public sealed class PlayerCloudAutoSaveConfig
    {
        [SerializeField]
        private bool isEnabled;
        [SerializeField]
        private float intervalSeconds = 60f;

        public bool IsEnabled => isEnabled;
        public float IntervalSeconds => intervalSeconds;

        public void Validate()
        {
            if (isEnabled && (float.IsNaN(intervalSeconds) || float.IsInfinity(intervalSeconds) ||
                intervalSeconds < 5f || intervalSeconds > 86400f))
            {
                throw new InvalidOperationException("Cloud auto-save interval must be between 5 and 86400 seconds.");
            }
        }
    }
}
