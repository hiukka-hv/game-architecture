using System;
using UnityEngine;

namespace Game.Persistent
{
    [Serializable]
    public sealed class PlayerProgressStorageConfig
    {
        public const int DefaultMaximumPayloadBytes = 1024 * 1024;
        public const int DefaultMaximumEnvelopeBytes = 3 * 1024 * 1024;

        [SerializeField]
        [Min(1)]
        private int maximumPayloadBytes = DefaultMaximumPayloadBytes;

        [SerializeField]
        [Min(1)]
        private int maximumEnvelopeBytes = DefaultMaximumEnvelopeBytes;

        public int MaximumPayloadBytes => maximumPayloadBytes;
        public int MaximumEnvelopeBytes => maximumEnvelopeBytes;

        public void Validate()
        {
            if (maximumPayloadBytes < 1 || maximumEnvelopeBytes < 1)
            {
                throw new InvalidOperationException("Local progress capacities must be positive byte counts.");
            }
        }
    }
}
