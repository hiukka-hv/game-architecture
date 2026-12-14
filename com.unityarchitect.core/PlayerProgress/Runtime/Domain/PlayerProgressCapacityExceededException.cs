using System;

namespace UnityArchitect.Systems.PlayerProgress
{
    /// <summary>A configured capacity rejected data before ownership could be committed.</summary>
    public sealed class PlayerProgressCapacityExceededException : ArgumentException
    {
        public PlayerProgressCapacityExceededException(PlayerProgressCapacityKind kind, long maximumBytes)
            : base($"Player progress exceeds the {kind} capacity of {maximumBytes} bytes.")
        {
            if (!Enum.IsDefined(typeof(PlayerProgressCapacityKind), kind) || maximumBytes < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(maximumBytes));
            }
            Kind = kind;
            MaximumBytes = maximumBytes;
        }

        public PlayerProgressCapacityKind Kind { get; }
        public long MaximumBytes { get; }
    }
}
