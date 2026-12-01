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

    public sealed class GameFlowPerformanceSnapshot
    {
        public long SampledFrameCount { get; }
        public long MainThreadSampleCount { get; }
        public double MaximumMainThreadMilliseconds { get; }
        public long FramesOverTargetBudget { get; }
        public long FramesOverHitchBudget { get; }
        public long GcSampleCount { get; }
        public long TotalGcAllocatedBytes { get; }
        public long MaximumGcAllocatedBytes { get; }

        public bool HasMainThreadSamples =>
            MainThreadSampleCount > 0;

        public bool HasGcSamples =>
            GcSampleCount > 0;

        internal GameFlowPerformanceSnapshot(
            long sampledFrameCount,
            long mainThreadSampleCount,
            double maximumMainThreadMilliseconds,
            long framesOverTargetBudget,
            long framesOverHitchBudget,
            long gcSampleCount,
            long totalGcAllocatedBytes,
            long maximumGcAllocatedBytes)
        {
            SampledFrameCount = sampledFrameCount;
            MainThreadSampleCount = mainThreadSampleCount;
            MaximumMainThreadMilliseconds =
                maximumMainThreadMilliseconds;
            FramesOverTargetBudget = framesOverTargetBudget;
            FramesOverHitchBudget = framesOverHitchBudget;
            GcSampleCount = gcSampleCount;
            TotalGcAllocatedBytes = totalGcAllocatedBytes;
            MaximumGcAllocatedBytes = maximumGcAllocatedBytes;
        }
    }

    public interface IGameFlowDiagnostics
    {
        GameFlowDiagnosticsSnapshot GetSnapshot();
    }

    internal sealed class GameFlowDiagnostics : IGameFlowDiagnostics
    {
        private const long TargetFrameNanoseconds = 16666667L;
        private const long HitchFrameNanoseconds = 33333333L;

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
                    long duration = Math.Max(
                        0L,
                        mainThreadNanoseconds);

                    _mainThreadSampleCount++;
                    _maximumMainThreadNanoseconds = Math.Max(
                        _maximumMainThreadNanoseconds,
                        duration);

                    if (duration > TargetFrameNanoseconds)
                    {
                        _framesOverTargetBudget++;
                    }

                    if (duration > HitchFrameNanoseconds)
                    {
                        _framesOverHitchBudget++;
                    }
                }

                if (hasGcSample)
                {
                    long allocatedBytes = Math.Max(
                        0L,
                        gcAllocatedBytes);

                    _gcSampleCount++;
                    _totalGcAllocatedBytes = AddSaturated(
                        _totalGcAllocatedBytes,
                        allocatedBytes);
                    _maximumGcAllocatedBytes = Math.Max(
                        _maximumGcAllocatedBytes,
                        allocatedBytes);
                }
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
                    : TimeSpan.FromSeconds(
                        (endTimestamp - _startedTimestamp) /
                        (double)Stopwatch.Frequency);

                GameFlowPerformanceSnapshot performance =
                    new GameFlowPerformanceSnapshot(
                        _sampledFrameCount,
                        _mainThreadSampleCount,
                        _maximumMainThreadNanoseconds / 1000000d,
                        _framesOverTargetBudget,
                        _framesOverHitchBudget,
                        _gcSampleCount,
                        _totalGcAllocatedBytes,
                        _maximumGcAllocatedBytes);

                return new GameFlowDiagnosticsSnapshot(
                    _state,
                    _startedAtUtc,
                    duration,
                    _error,
                    Array.AsReadOnly(steps),
                    performance);
            }
        }

        private static long AddSaturated(
            long current,
            long value)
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

    internal static class GameFlowDiagnosticError
    {
        public static string Message(Exception exception)
        {
            if (exception == null)
            {
                return string.Empty;
            }

            try
            {
                return exception.Message ?? string.Empty;
            }
            catch (Exception)
            {
                return exception.GetType().Name;
            }
        }

        public static string Step(Exception exception)
        {
            return exception == null ? string.Empty : exception.GetType().Name + ": " + Message(exception);
        }

        public static string Run(Exception exception)
        {
            if (exception == null)
            {
                return string.Empty;
            }

            try
            {
                return exception.ToString() ?? Step(exception);
            }
            catch (Exception)
            {
                return Step(exception);
            }
        }
    }
}
