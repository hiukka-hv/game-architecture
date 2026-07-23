using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace UnityArchitect.GameFlow
{
    public enum GameFlowRunState
    {
        NotStarted = 0,
        Running = 1,
        Succeeded = 2,
        Failed = 3,
        Cancelled = 4
    }

    public enum GameFlowStepState
    {
        Running = 0,
        Succeeded = 1,
        Failed = 2,
        Cancelled = 3
    }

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

    public sealed class GameFlowDiagnosticsSnapshot
    {
        public GameFlowRunState State { get; }
        public DateTimeOffset? StartedAtUtc { get; }
        public TimeSpan Duration { get; }
        public string Error { get; }
        public IReadOnlyList<GameFlowStepDiagnostic> Steps { get; }

        internal GameFlowDiagnosticsSnapshot(
            GameFlowRunState state,
            DateTimeOffset? startedAtUtc,
            TimeSpan duration,
            string error,
            IReadOnlyList<GameFlowStepDiagnostic> steps)
        {
            State = state;
            StartedAtUtc = startedAtUtc;
            Duration = duration;
            Error = error ?? string.Empty;
            Steps = steps ?? throw new ArgumentNullException(nameof(steps));
        }
    }

    public interface IGameFlowDiagnostics
    {
        GameFlowDiagnosticsSnapshot GetSnapshot();
    }

    internal sealed class GameFlowDiagnostics : IGameFlowDiagnostics
    {
        private readonly object _gate = new object();
        private readonly List<MutableStep> _steps = new List<MutableStep>();
        private GameFlowRunState _state;
        private DateTimeOffset? _startedAtUtc;
        private long _startedTimestamp;
        private long _finishedTimestamp;
        private long _nextSequence;
        private string _error = string.Empty;

        public void BeginRun()
        {
            lock (_gate)
            {
                _steps.Clear();
                _state = GameFlowRunState.Running;
                _startedAtUtc = DateTimeOffset.UtcNow;
                _startedTimestamp = Stopwatch.GetTimestamp();
                _finishedTimestamp = 0;
                _nextSequence = 0;
                _error = string.Empty;
            }
        }

        public long BeginStep(
            string phaseName,
            string stepName,
            int attempt,
            int maximumAttempts)
        {
            lock (_gate)
            {
                long sequence = ++_nextSequence;
                _steps.Add(
                    new MutableStep(
                        sequence,
                        phaseName,
                        stepName,
                        attempt,
                        maximumAttempts,
                        Stopwatch.GetTimestamp()));
                return sequence;
            }
        }

        public void CompleteStep(
            long sequence,
            GameFlowStepState state,
            string action = null,
            Exception exception = null)
        {
            lock (_gate)
            {
                for (int index = _steps.Count - 1; index >= 0; index--)
                {
                    if (_steps[index].Sequence != sequence)
                    {
                        continue;
                    }

                    _steps[index].Complete(state, action, exception);
                    return;
                }
            }
        }

        public void CompleteRun(
            GameFlowRunState state,
            Exception exception = null)
        {
            lock (_gate)
            {
                _state = state;
                _finishedTimestamp = Stopwatch.GetTimestamp();
                _error = exception?.ToString() ?? string.Empty;
            }
        }

        public GameFlowDiagnosticsSnapshot GetSnapshot()
        {
            lock (_gate)
            {
                GameFlowStepDiagnostic[] steps =
                    new GameFlowStepDiagnostic[_steps.Count];

                for (int index = 0; index < _steps.Count; index++)
                {
                    steps[index] = _steps[index].Snapshot();
                }

                long endTimestamp = _state == GameFlowRunState.Running
                    ? Stopwatch.GetTimestamp()
                    : _finishedTimestamp;

                TimeSpan duration = _startedTimestamp == 0 || endTimestamp == 0
                    ? TimeSpan.Zero
                    : TimeSpan.FromSeconds(
                        (endTimestamp - _startedTimestamp) /
                        (double)Stopwatch.Frequency);

                return new GameFlowDiagnosticsSnapshot(
                    _state,
                    _startedAtUtc,
                    duration,
                    _error,
                    Array.AsReadOnly(steps));
            }
        }

        private sealed class MutableStep
        {
            private readonly long _startedTimestamp;
            private long _finishedTimestamp;
            private GameFlowStepState _state;
            private string _action = string.Empty;
            private string _error = string.Empty;

            public long Sequence { get; }
            public string PhaseName { get; }
            public string StepName { get; }
            public int Attempt { get; }
            public int MaximumAttempts { get; }

            public MutableStep(
                long sequence,
                string phaseName,
                string stepName,
                int attempt,
                int maximumAttempts,
                long startedTimestamp)
            {
                Sequence = sequence;
                PhaseName = phaseName;
                StepName = stepName;
                Attempt = attempt;
                MaximumAttempts = maximumAttempts;
                _startedTimestamp = startedTimestamp;
                _state = GameFlowStepState.Running;
            }

            public void Complete(
                GameFlowStepState state,
                string action,
                Exception exception)
            {
                _state = state;
                _action = action ?? string.Empty;
                _error = exception == null
                    ? string.Empty
                    : exception.GetType().Name + ": " + exception.Message;
                _finishedTimestamp = Stopwatch.GetTimestamp();
            }

            public GameFlowStepDiagnostic Snapshot()
            {
                long endTimestamp = _finishedTimestamp == 0
                    ? Stopwatch.GetTimestamp()
                    : _finishedTimestamp;

                TimeSpan duration = TimeSpan.FromSeconds(
                    (endTimestamp - _startedTimestamp) /
                    (double)Stopwatch.Frequency);

                return new GameFlowStepDiagnostic(
                    Sequence,
                    PhaseName,
                    StepName,
                    Attempt,
                    MaximumAttempts,
                    _state,
                    duration,
                    _action,
                    _error);
            }
        }
    }
}
