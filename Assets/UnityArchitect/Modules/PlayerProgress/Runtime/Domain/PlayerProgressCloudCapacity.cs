using System;

namespace UnityArchitect.Systems.PlayerProgress
{
    /// <summary>Immutable application budgets; these do not describe available server quota.</summary>
    public sealed class PlayerProgressCloudCapacity
    {
        public PlayerProgressCloudCapacity(int maximumPayloadBytes, int maximumEnvelopeBytes)
        {
            if (maximumPayloadBytes < 1 || maximumEnvelopeBytes < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(maximumPayloadBytes));
            }
            MaximumPayloadBytes = maximumPayloadBytes;
            MaximumEnvelopeBytes = maximumEnvelopeBytes;
        }

        public int MaximumPayloadBytes { get; }
        public int MaximumEnvelopeBytes { get; }

        public void ValidateSnapshot(PlayerProgressSnapshot snapshot)
        {
            if (snapshot == null)
            {
                throw new ArgumentNullException(nameof(snapshot));
            }
            long size = 0;
            foreach (PlayerProgressSection section in snapshot.Sections)
            {
                size += section.PayloadSize;
            }
            if (size > MaximumPayloadBytes)
            {
                throw new PlayerProgressCapacityExceededException(
                    PlayerProgressCapacityKind.CloudPayload, MaximumPayloadBytes);
            }
        }

        public void ValidateEnvelope(byte[] envelope)
        {
            if (envelope == null || envelope.Length == 0)
            {
                throw new ArgumentException("A cloud envelope is required.", nameof(envelope));
            }
            if (envelope.Length > MaximumEnvelopeBytes)
            {
                throw new PlayerProgressCapacityExceededException(
                    PlayerProgressCapacityKind.CloudEnvelope, MaximumEnvelopeBytes);
            }
        }
    }
}
