using System;
using UnityArchitect.Platforms.Unity.PlayerProgress;
using UnityEngine;

namespace Game.Persistent
{
    [Serializable]
    public sealed class UnityPlayerProgressCapacityConfig
    {
        [SerializeField]
        [Min(1)]
        private int maximumPayloadBytes = UnityCloudSaveCapacityOptions.DefaultMaximumPayloadBytes;

        [SerializeField]
        [Min(1)]
        private int maximumEnvelopeBytes = UnityCloudSaveCapacityOptions.DefaultMaximumEnvelopeBytes;

        [SerializeField]
        [Min(1)]
        private int maximumRequestBytes = UnityCloudSaveCapacityOptions.DefaultMaximumRequestBytes;

        [SerializeField]
        [Min(1)]
        private int maximumResponseBytes = UnityCloudSaveCapacityOptions.DefaultMaximumResponseBytes;

        [SerializeField]
        [Min(1)]
        private int maximumReadBytes = UnityCloudSaveCapacityOptions.DefaultMaximumReadBytes;

        public UnityCloudSaveCapacityOptions Capture()
        {
            return new UnityCloudSaveCapacityOptions(maximumPayloadBytes, maximumEnvelopeBytes,
                maximumRequestBytes, maximumResponseBytes, maximumReadBytes);
        }
    }
}
