using System;
using UnityArchitect.Systems.PlayerProgress;

namespace UnityArchitect.Platforms.Unity.PlayerProgress
{
    /// <summary>One immutable budget shared by wire encoding, discovery and HTTP transport.</summary>
    public sealed class UnityCloudSaveCapacityOptions
    {
        public const int DefaultMaximumPayloadBytes = 1024 * 1024;
        public const int DefaultMaximumEnvelopeBytes = 3 * 1024 * 1024;
        public const int DefaultMaximumRequestBytes = 4 * 1024 * 1024;
        public const int DefaultMaximumResponseBytes = 4 * 1024 * 1024;
        public const int DefaultMaximumReadBytes = 8 * 1024 * 1024;

        public UnityCloudSaveCapacityOptions(
            int maximumPayloadBytes = DefaultMaximumPayloadBytes,
            int maximumEnvelopeBytes = DefaultMaximumEnvelopeBytes,
            int maximumRequestBytes = DefaultMaximumRequestBytes,
            int maximumResponseBytes = DefaultMaximumResponseBytes,
            int maximumReadBytes = DefaultMaximumReadBytes)
        {
            Capacity = new PlayerProgressCloudCapacity(maximumPayloadBytes, maximumEnvelopeBytes);
            if (maximumRequestBytes <= maximumEnvelopeBytes || maximumResponseBytes <= maximumEnvelopeBytes ||
                maximumReadBytes < maximumEnvelopeBytes)
            {
                throw new ArgumentException("HTTP budgets must exceed the envelope budget; " +
                    "the aggregate read budget must contain at least one envelope.");
            }
            MaximumRequestBytes = maximumRequestBytes;
            MaximumResponseBytes = maximumResponseBytes;
            MaximumReadBytes = maximumReadBytes;
        }

        public PlayerProgressCloudCapacity Capacity { get; }
        public int MaximumRequestBytes { get; }
        public int MaximumResponseBytes { get; }
        public int MaximumReadBytes { get; }

        internal static UnityCloudSaveCapacityOptions Legacy(int maximumPayloadBytes)
        {
            return new UnityCloudSaveCapacityOptions(maximumPayloadBytes,
                PlayerProgressPendingUpload.MaximumEnvelopeBytes, 256 * 1024, 256 * 1024, 2 * 1024 * 1024);
        }
    }
}
