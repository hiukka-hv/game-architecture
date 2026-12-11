using System;

namespace UnityArchitect.Systems.Tutorial
{
    /// <summary>
    /// One step of a tutorial: its text, what it is about, how it looks, which taps reach the game, whether game
    /// time stops, how long it waits before showing and what finishes it. The target and style are names the game
    /// and the overlay resolve, so the service never knows what they are. Immutable.
    /// </summary>
    public sealed class TutorialStep
    {
        public TutorialStep(string id, string textKey, string targetId, string style, TutorialInputPolicy input,
            bool pausesGame, double delaySeconds, ITutorialCondition completion)
        {
            Id = id ?? string.Empty;
            TextKey = textKey ?? string.Empty;
            TargetId = targetId ?? string.Empty;
            Style = style ?? string.Empty;
            Input = input;
            PausesGame = pausesGame;
            DelaySeconds = Math.Max(0.0, delaySeconds);
            Completion = completion ?? throw new ArgumentNullException(nameof(completion));
        }

        public string Id { get; }
        public string TextKey { get; }

        /// <summary>The thing the step is about, resolved by the game; empty for none.</summary>
        public string TargetId { get; }

        /// <summary>The overlay look to use, by name; empty for the overlay's default.</summary>
        public string Style { get; }

        public TutorialInputPolicy Input { get; }
        public bool PausesGame { get; }
        public double DelaySeconds { get; }
        public ITutorialCondition Completion { get; }
        public bool HasTarget => TargetId.Length > 0;
    }
}
