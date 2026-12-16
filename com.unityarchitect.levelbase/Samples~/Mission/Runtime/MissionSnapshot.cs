using System;
using Game.Gameplay;

namespace Game.Mission
{
    public readonly struct MissionSnapshot : IEquatable<MissionSnapshot>
    {
        public int CollectedEnergy { get; }
        public int TargetEnergy { get; }
        public float RemainingSeconds { get; }
        public bool IsRunning { get; }
        public bool IsCompleted { get; }
        public bool IsSuccessful { get; }

        public MissionSnapshot(
            int collectedEnergy,
            int targetEnergy,
            float remainingSeconds,
            bool isRunning,
            bool isCompleted,
            bool isSuccessful)
        {
            if (collectedEnergy < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(collectedEnergy));
            }

            if (targetEnergy <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(targetEnergy));
            }

            if (float.IsNaN(remainingSeconds) ||
                float.IsInfinity(remainingSeconds) ||
                remainingSeconds < 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(remainingSeconds));
            }

            if (isRunning && isCompleted)
            {
                throw new ArgumentException(
                    "A mission snapshot cannot be running and completed.");
            }

            if (isSuccessful && !isCompleted)
            {
                throw new ArgumentException(
                    "A successful mission snapshot must be completed.");
            }

            CollectedEnergy = collectedEnergy;
            TargetEnergy = targetEnergy;
            RemainingSeconds = remainingSeconds;
            IsRunning = isRunning;
            IsCompleted = isCompleted;
            IsSuccessful = isSuccessful;
        }

        public bool Equals(MissionSnapshot other)
        {
            return CollectedEnergy == other.CollectedEnergy &&
                   TargetEnergy == other.TargetEnergy &&
                   RemainingSeconds.Equals(other.RemainingSeconds) &&
                   IsRunning == other.IsRunning &&
                   IsCompleted == other.IsCompleted &&
                   IsSuccessful == other.IsSuccessful;
        }

        public override bool Equals(object value) =>
            value is MissionSnapshot other && Equals(other);

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = CollectedEnergy;
                hash = (hash * 397) ^ TargetEnergy;
                hash = (hash * 397) ^ RemainingSeconds.GetHashCode();
                hash = (hash * 397) ^ IsRunning.GetHashCode();
                hash = (hash * 397) ^ IsCompleted.GetHashCode();
                hash = (hash * 397) ^ IsSuccessful.GetHashCode();
                return hash;
            }
        }
    }
}
