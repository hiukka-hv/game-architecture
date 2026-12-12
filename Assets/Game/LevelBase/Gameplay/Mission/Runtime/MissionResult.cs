using System;
using Game.Gameplay;

namespace Game.Mission
{
    public readonly struct MissionResult : IEquatable<MissionResult>
    {
        public long Sequence { get; }
        public MissionSnapshot Snapshot { get; }
        public float BestRemainingSeconds { get; }

        public MissionResult(
            MissionSnapshot snapshot,
            float bestRemainingSeconds)
            : this(0L, snapshot, bestRemainingSeconds)
        {
        }

        internal MissionResult(
            long sequence,
            MissionSnapshot snapshot,
            float bestRemainingSeconds)
        {
            Validate(sequence, snapshot, bestRemainingSeconds);
            Sequence = sequence;
            Snapshot = snapshot;
            BestRemainingSeconds = bestRemainingSeconds;
        }

        public bool Equals(MissionResult other) =>
            Sequence == other.Sequence &&
            Snapshot.Equals(other.Snapshot) &&
            BestRemainingSeconds.Equals(other.BestRemainingSeconds);

        public override bool Equals(object value) =>
            value is MissionResult other && Equals(other);

        public override int GetHashCode()
        {
            unchecked
            {
                int hashCode = Sequence.GetHashCode();
                hashCode = (hashCode * 397) ^ Snapshot.GetHashCode();
                return (hashCode * 397) ^
                       BestRemainingSeconds.GetHashCode();
            }
        }

        internal void Validate() =>
            Validate(Sequence, Snapshot, BestRemainingSeconds);

        private static void Validate(
            long sequence,
            MissionSnapshot snapshot,
            float bestRemainingSeconds)
        {
            if (sequence < 0L)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(sequence),
                    sequence,
                    "Mission result sequence cannot be negative.");
            }

            if (!snapshot.IsCompleted)
            {
                throw new ArgumentException(
                    "A mission result requires a completed snapshot.",
                    nameof(snapshot));
            }

            if (float.IsNaN(bestRemainingSeconds) ||
                float.IsInfinity(bestRemainingSeconds) ||
                bestRemainingSeconds < 0f)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(bestRemainingSeconds),
                    bestRemainingSeconds,
                    "Best remaining seconds must be finite and non-negative.");
            }
        }
    }
}
