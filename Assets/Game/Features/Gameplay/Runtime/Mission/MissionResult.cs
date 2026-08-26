using System;

namespace Game.Gameplay
{
    public readonly struct MissionResult : IEquatable<MissionResult>
    {
        public MissionSnapshot Snapshot { get; }
        public float BestRemainingSeconds { get; }

        public MissionResult(
            MissionSnapshot snapshot,
            float bestRemainingSeconds)
        {
            Validate(snapshot, bestRemainingSeconds);
            Snapshot = snapshot;
            BestRemainingSeconds = bestRemainingSeconds;
        }

        public bool Equals(MissionResult other) =>
            Snapshot.Equals(other.Snapshot) &&
            BestRemainingSeconds.Equals(other.BestRemainingSeconds);

        public override bool Equals(object value) =>
            value is MissionResult other && Equals(other);

        public override int GetHashCode()
        {
            unchecked
            {
                return (Snapshot.GetHashCode() * 397) ^
                       BestRemainingSeconds.GetHashCode();
            }
        }

        internal void Validate() =>
            Validate(Snapshot, BestRemainingSeconds);

        private static void Validate(
            MissionSnapshot snapshot,
            float bestRemainingSeconds)
        {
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
