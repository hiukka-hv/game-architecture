using System;
using System.Collections.Generic;

namespace UnityArchitect.GameFlow
{
    public sealed class GameFlowDiagnosticsSnapshot
    {
        public GameFlowRunState State { get; }
        public DateTimeOffset? StartedAtUtc { get; }
        public TimeSpan Duration { get; }
        public string Error { get; }
        public IReadOnlyList<GameFlowStepDiagnostic> Steps { get; }
        public GameFlowPerformanceSnapshot Performance { get; }

        internal GameFlowDiagnosticsSnapshot(
            GameFlowRunState state,
            DateTimeOffset? startedAtUtc,
            TimeSpan duration,
            string error,
            IReadOnlyList<GameFlowStepDiagnostic> steps,
            GameFlowPerformanceSnapshot performance)
        {
            State = state;
            StartedAtUtc = startedAtUtc;
            Duration = duration;
            Error = error ?? string.Empty;
            Steps = steps ?? throw new ArgumentNullException(nameof(steps));
            Performance = performance
                ?? throw new ArgumentNullException(nameof(performance));
        }
    }
}
