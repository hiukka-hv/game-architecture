using System;

namespace UnityArchitect.GameFlow
{
    public sealed class GameFlowStepDiagnostic
    {
        public long Sequence { get; }
        public string PhaseName { get; }
        public string StepName { get; }
        public int Attempt { get; }
        public int MaximumAttempts { get; }
        public GameFlowStepState State { get; }
        public TimeSpan Duration { get; }
        public string Action { get; }
        public string Error { get; }

        internal GameFlowStepDiagnostic(
            long sequence,
            string phaseName,
            string stepName,
            int attempt,
            int maximumAttempts,
            GameFlowStepState state,
            TimeSpan duration,
            string action,
            string error)
        {
            Sequence = sequence;
            PhaseName = phaseName;
            StepName = stepName;
            Attempt = attempt;
            MaximumAttempts = maximumAttempts;
            State = state;
            Duration = duration;
            Action = action ?? string.Empty;
            Error = error ?? string.Empty;
        }
    }
}
