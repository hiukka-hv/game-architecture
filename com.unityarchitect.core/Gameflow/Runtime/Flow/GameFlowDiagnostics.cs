using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace UnityArchitect.GameFlow
{
    internal sealed class GameFlowDiagnostics : IGameFlowDiagnostics
    {
        private const long DefaultTargetFrameNanoseconds = 16666667L;
        private const long DefaultHitchFrameNanoseconds = 33333333L;

        private readonly object _gate = new object();
        private readonly List<MutableStep> _steps = new List<MutableStep>();
        private GameFlowRunState _state;
        private DateTimeOffset? _startedAtUtc;
        private long _startedTimestamp;
        private long _finishedTimestamp;
        private long _nextSequence;
        private string _error = string.Empty;
        private long _sampledFrameCount;
        private long _mainThreadSampleCount;
        private long _maximumMainThreadNanoseconds;
        private long _framesOverTargetBudget;
        private long _framesOverHitchBudget;
        private long _gcSampleCount;
        private long _totalGcAllocatedBytes;
        private long _maximumGcAllocatedBytes;
        private long _targetFrameNanoseconds = DefaultTargetFrameNanoseconds;
        private long _hitchFrameNanoseconds = DefaultHitchFrameNanoseconds;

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
                _sampledFrameCount = 0;
                _mainThreadSampleCount = 0;
                _maximumMainThreadNanoseconds = 0;
                _framesOverTargetBudget = 0;
                _framesOverHitchBudget = 0;
                _gcSampleCount = 0;
                _totalGcAllocatedBytes = 0;
                _maximumGcAllocatedBytes = 0;
            }
        }

        /// <summary>Sets the frame rate budgets count against; a hitch lasts longer than two budgets.</summary>
        public void SetTargetFrameRate(double framesPerSecond)
        {
            if (double.IsNaN(framesPerSecond) || double.IsInfinity(framesPerSecond) || framesPerSecond <= 0d)
            {
                throw new ArgumentOutOfRangeException(nameof(framesPerSecond));
            }

            lock (_gate)
            {
                _targetFrameNanoseconds = (long)Math.Round(1000000000d / framesPerSecond);
                _hitchFrameNanoseconds = (long)Math.Round(2000000000d / framesPerSecond);
            }
        }

        public void RecordPerformanceFrame(
            bool hasMainThreadSample,
            long mainThreadNanoseconds,
            bool hasGcSample,
            long gcAllocatedBytes)
        {
            lock (_gate)
            {
                _sampledFrameCount++;

                if (hasMainThreadSample)
                {
                    long duration = Math.Max(0L, mainThreadNanoseconds);

                    _mainThreadSampleCount++;
                    _maximumMainThreadNanoseconds = Math.Max(_maximumMainThreadNanoseconds, duration);

                    if (duration > _targetFrameNanoseconds)
                    {
                        _framesOverTargetBudget++;
                    }

                    if (duration > _hitchFrameNanoseconds)
                    {
                        _framesOverHitchBudget++;
                    }
                }

                if (hasGcSample)
                {
                    long allocatedBytes = Math.Max(0L, gcAllocatedBytes);

                    _gcSampleCount++;
                    _totalGcAllocatedBytes = AddSaturated(_totalGcAllocatedBytes, allocatedBytes);
                    _maximumGcAllocatedBytes = Math.Max(_maximumGcAllocatedBytes, allocatedBytes);
                }
            }
        }

        public long BeginStep(string phaseName, string stepName, int attempt, int maximumAttempts)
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

        public void CompleteStep(long sequence, GameFlowStepState state, string action = null, Exception exception = null)
        {
            long finishedTimestamp = Stopwatch.GetTimestamp();
            string error = GameFlowDiagnosticError.Step(exception);
            lock (_gate)
            {
                for (int index = _steps.Count - 1; index >= 0; index--)
                {
                    if (_steps[index].Sequence != sequence)
                    {
                        continue;
                    }

                    _steps[index].Complete(state, action, error, finishedTimestamp);
                    return;
                }
            }
        }

        public void CompleteRun(GameFlowRunState state, Exception exception = null)
        {
            long finishedTimestamp = Stopwatch.GetTimestamp();
            string error = GameFlowDiagnosticError.Run(exception);
            lock (_gate)
            {
                _state = state;
                _finishedTimestamp = finishedTimestamp;
                _error = error;
            }
        }

        public GameFlowDiagnosticsSnapshot GetSnapshot()
        {
            lock (_gate)
            {
                long now = Stopwatch.GetTimestamp();
                GameFlowStepDiagnostic[] steps = new GameFlowStepDiagnostic[_steps.Count];

                for (int index = 0; index < _steps.Count; index++)
                {
                    steps[index] = _steps[index].Snapshot(now);
                }

                long endTimestamp = _state == GameFlowRunState.Running
                    ? now
                    : _finishedTimestamp;

                TimeSpan duration = _startedTimestamp == 0 || endTimestamp == 0
                    ? TimeSpan.Zero
                    : TimeSpan.FromSeconds((endTimestamp - _startedTimestamp) / (double)Stopwatch.Frequency);

                GameFlowPerformanceSnapshot performance =
                    new GameFlowPerformanceSnapshot(
                        _sampledFrameCount,
                        _mainThreadSampleCount,
                        _maximumMainThreadNanoseconds / 1000000d,
                        _framesOverTargetBudget,
                        _framesOverHitchBudget,
                        _gcSampleCount,
                        _totalGcAllocatedBytes,
                        _maximumGcAllocatedBytes,
                        _targetFrameNanoseconds / 1000000d);

                return new GameFlowDiagnosticsSnapshot(
                    _state,
                    _startedAtUtc,
                    duration,
                    _error,
                    Array.AsReadOnly(steps),
                    performance);
            }
        }

        private static long AddSaturated(long current, long value)
        {
            return long.MaxValue - current < value
                ? long.MaxValue
                : current + value;
        }

        private sealed class MutableStep
        {
            private readonly long _startedTimestamp;
            private GameFlowStepState _state;
            private string _action = string.Empty;
            private string _error = string.Empty;
            private GameFlowStepDiagnostic _terminalSnapshot;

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

            public void Complete(GameFlowStepState state, string action, string error, long finishedTimestamp)
            {
                _state = state;
                _action = action ?? string.Empty;
                _error = error;
                _terminalSnapshot = CreateSnapshot(finishedTimestamp);
            }

            public GameFlowStepDiagnostic Snapshot(long now)
            {
                return _terminalSnapshot ?? CreateSnapshot(now);
            }

            private GameFlowStepDiagnostic CreateSnapshot(long endTimestamp)
            {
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
