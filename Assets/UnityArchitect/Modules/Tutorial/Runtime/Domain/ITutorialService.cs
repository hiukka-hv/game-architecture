using System;

namespace UnityArchitect.Systems.Tutorial
{
    /// <summary>
    /// Runs tutorials: starts a registered one when a signal meets its start condition and it is not done, shows its
    /// steps one at a time, and saves it as done after the last. One runs at a time; others started meanwhile wait
    /// in order. Main thread only.
    /// </summary>
    public interface ITutorialService
    {
        /// <summary>The step showing, or null.</summary>
        TutorialStep CurrentStep { get; }

        /// <summary>The id of the tutorial running, or null.</summary>
        string CurrentTutorialId { get; }

        /// <summary>A step is showing (after its delay).</summary>
        event Action<TutorialStep> StepShown;

        /// <summary>The step showing is gone: done, skipped or stopped.</summary>
        event Action<TutorialStep> StepHidden;

        /// <summary>A tutorial finished its last step, or was skipped, and is saved as done.</summary>
        event Action<string> TutorialCompleted;

        /// <summary>Adds a tutorial; one with the same id replaces it.</summary>
        void Register(TutorialDefinition definition);

        /// <summary>Adds a gate every step asks before it shows; adding it twice does nothing.</summary>
        void AddStepGate(ITutorialStepGate gate);

        void RemoveStepGate(ITutorialStepGate gate);

        /// <summary>Starts tutorials the signal meets and finishes the step it meets.</summary>
        void Raise(TutorialSignal signal);

        /// <summary>Advances time, in real seconds, for step delays and timed steps.</summary>
        void Tick(double seconds);

        /// <summary>
        /// True when a tap on <paramref name="targetId"/> may reach the game under the showing step's input policy.
        /// </summary>
        bool Allows(string targetId);

        /// <summary>
        /// The view tells whether it cannot find the showing step's target. While it is missing, a
        /// <see cref="TutorialInputPolicy.TargetOnly"/> step allows every tap, so the player is never stuck.
        /// </summary>
        void SetTargetMissing(bool isMissing);

        /// <summary>Ends the running tutorial and saves it as done.</summary>
        void Skip();

        /// <summary>Stops the running tutorial and drops the waiting ones without saving; they can start again.</summary>
        void Stop();
    }
}
