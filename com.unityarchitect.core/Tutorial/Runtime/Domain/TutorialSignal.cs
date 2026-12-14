using System;

namespace UnityArchitect.Systems.Tutorial
{
    /// <summary>
    /// Something that happened, sent to the tutorial service: a game event the game names itself ("level.start" with
    /// the level number as argument), or a tap the overlay reports. Immutable.
    /// </summary>
    public readonly struct TutorialSignal : IEquatable<TutorialSignal>
    {
        /// <summary>Sent by the overlay when a tap lands inside the step's target.</summary>
        public const string TapTargetName = "tutorial.tap-target";

        /// <summary>Sent by the overlay when a tap lands anywhere while a step waits for one.</summary>
        public const string TapAnywhereName = "tutorial.tap-anywhere";

        public TutorialSignal(string name, string argument = null)
        {
            if (string.IsNullOrEmpty(name))
            {
                throw new ArgumentException("A signal needs a name.", nameof(name));
            }

            Name = name;
            Argument = argument ?? string.Empty;
        }

        public string Name { get; }
        public string Argument { get; }
        public bool IsEmpty => Name == null;

        public bool Equals(TutorialSignal other) => Name == other.Name && Argument == other.Argument;
        public override bool Equals(object obj) => obj is TutorialSignal other && Equals(other);
        public override int GetHashCode() => ((Name?.GetHashCode() ?? 0) * 397) ^ (Argument?.GetHashCode() ?? 0);
        public override string ToString() => string.IsNullOrEmpty(Argument) ? Name : Name + ":" + Argument;
    }
}
