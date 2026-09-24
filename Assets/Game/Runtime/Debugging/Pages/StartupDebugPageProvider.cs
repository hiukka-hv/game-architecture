using System;
using UnityArchitect.Core.Diagnostics;
using UnityArchitect.GameFlow;

namespace Game.Debugging
{
    public sealed class StartupDebugPageProvider :
        IDebugPageProvider,
        IDebugPageGroupProvider
    {
        private const int VisibleStepCount = 10;
        private readonly IGameFlowDiagnostics _diagnostics;
        private readonly IGameFlowProgress _progress;

        public string Id => "startup";
        public string DisplayName => "Startup";
        public int Order => 2;
        public DebugPageGroup Group => DebugPageGroup.Overview;

        public StartupDebugPageProvider(
            IGameFlowDiagnostics diagnostics,
            IGameFlowProgress progress)
        {
            _diagnostics = diagnostics
                ?? throw new ArgumentNullException(nameof(diagnostics));
            _progress = progress
                ?? throw new ArgumentNullException(nameof(progress));
        }

        public DebugPage CreatePage()
        {
            DebugPageBuilder builder =
                new DebugPageBuilder(Id, DisplayName)
                    .Header("Game Flow")
                    .Value("State", GetState)
                    .Value("Started UTC", GetStartedAt)
                    .Value("Total Duration", GetDuration)
                    .Value("Overall Progress", GetOverallProgress)
                    .Value("Current Operation", GetCurrentOperation)
                    .Value("Progress Message", GetProgressMessage)
                    .Value("Attempts", GetAttemptSummary)
                    .Value("Last Error", GetLastError)
                    .Header("Performance")
                    .Value("Max Main Thread", GetMaximumMainThreadTime)
                    .Value("Frames > 16.7 / 33.3 ms", GetFrameBudgetSummary)
                    .Value("Max GC / Frame", GetMaximumGcAllocation)
                    .Value("Startup GC Total", GetTotalGcAllocation)
                    .Header("Recent Step Attempts");

            for (int index = 0; index < VisibleStepCount; index++)
            {
                int recentIndex = index;
                builder.Value(
                    $"#{index + 1}",
                    () => GetRecentStep(recentIndex));
            }

            return builder.Build();
        }

        private string GetState()
        {
            return _diagnostics.GetSnapshot().State.ToString();
        }

        private string GetStartedAt()
        {
            DateTimeOffset? value =
                _diagnostics.GetSnapshot().StartedAtUtc;

            return value.HasValue
                ? value.Value.ToString("O")
                : "Not started";
        }

        private string GetDuration()
        {
            return $"{_diagnostics.GetSnapshot().Duration.TotalSeconds:0.000}s";
        }

        private string GetAttemptSummary()
        {
            GameFlowDiagnosticsSnapshot snapshot =
                _diagnostics.GetSnapshot();

            int succeeded = 0;
            int failed = 0;
            int cancelled = 0;

            for (int index = 0; index < snapshot.Steps.Count; index++)
            {
                switch (snapshot.Steps[index].State)
                {
                    case GameFlowStepState.Succeeded:
                        succeeded++;
                        break;
                    case GameFlowStepState.Failed:
                        failed++;
                        break;
                    case GameFlowStepState.Cancelled:
                        cancelled++;
                        break;
                }
            }

            return $"All={snapshot.Steps.Count}, OK={succeeded}, " +
                   $"Failed={failed}, Cancelled={cancelled}";
        }

        private string GetOverallProgress()
        {
            return $"{_progress.GetDisplaySnapshot().OverallProgress * 100f:0.0}%";
        }

        private string GetCurrentOperation()
        {
            GameFlowDisplayProgressSnapshot snapshot =
                _progress.GetDisplaySnapshot();

            return string.IsNullOrWhiteSpace(snapshot.CurrentOperation)
                ? "None"
                : snapshot.CurrentOperation;
        }

        private string GetProgressMessage()
        {
            string message =
                _progress.GetDisplaySnapshot().CurrentMessage;

            return string.IsNullOrWhiteSpace(message)
                ? "None"
                : message;
        }

        private string GetLastError()
        {
            GameFlowDiagnosticsSnapshot snapshot =
                _diagnostics.GetSnapshot();

            if (!string.IsNullOrWhiteSpace(snapshot.Error))
            {
                return FirstLine(snapshot.Error);
            }

            for (int index = snapshot.Steps.Count - 1; index >= 0; index--)
            {
                if (!string.IsNullOrWhiteSpace(snapshot.Steps[index].Error))
                {
                    return snapshot.Steps[index].Error;
                }
            }

            return "None";
        }

        private string GetMaximumMainThreadTime()
        {
            GameFlowPerformanceSnapshot performance =
                _diagnostics.GetSnapshot().Performance;

            return performance.HasMainThreadSamples
                ? $"{performance.MaximumMainThreadMilliseconds:0.00} ms"
                : "Unavailable in this build";
        }

        private string GetFrameBudgetSummary()
        {
            GameFlowPerformanceSnapshot performance =
                _diagnostics.GetSnapshot().Performance;

            return performance.HasMainThreadSamples
                ? $"{performance.FramesOverTargetBudget} / " +
                  $"{performance.FramesOverHitchBudget} " +
                  $"of {performance.MainThreadSampleCount}"
                : "Unavailable in this build";
        }

        private string GetMaximumGcAllocation()
        {
            GameFlowPerformanceSnapshot performance =
                _diagnostics.GetSnapshot().Performance;

            return performance.HasGcSamples
                ? FormatBytes(performance.MaximumGcAllocatedBytes)
                : "Unavailable in this build";
        }

        private string GetTotalGcAllocation()
        {
            GameFlowPerformanceSnapshot performance =
                _diagnostics.GetSnapshot().Performance;

            return performance.HasGcSamples
                ? FormatBytes(performance.TotalGcAllocatedBytes)
                : "Unavailable in this build";
        }

        private string GetRecentStep(int recentIndex)
        {
            GameFlowDiagnosticsSnapshot snapshot =
                _diagnostics.GetSnapshot();

            int index = snapshot.Steps.Count - recentIndex - 1;
            if (index < 0)
            {
                return "—";
            }

            GameFlowStepDiagnostic step = snapshot.Steps[index];
            string attempt = step.MaximumAttempts > 1
                ? $" {step.Attempt}/{step.MaximumAttempts}"
                : string.Empty;
            string action = string.IsNullOrWhiteSpace(step.Action)
                ? string.Empty
                : $", {step.Action}";

            return $"{step.PhaseName} / {step.StepName}{attempt}: " +
                   $"{step.State}, {step.Duration.TotalMilliseconds:0}ms" +
                   action;
        }

        private static string FirstLine(string value)
        {
            int newLine = value.IndexOf('\n');
            return newLine < 0
                ? value
                : value.Substring(0, newLine).TrimEnd('\r');
        }

        private static string FormatBytes(long bytes)
        {
            const double Kilobyte = 1024d;
            const double Megabyte = Kilobyte * 1024d;

            if (bytes >= Megabyte)
            {
                return $"{bytes / Megabyte:0.00} MB";
            }

            if (bytes >= Kilobyte)
            {
                return $"{bytes / Kilobyte:0.00} KB";
            }

            return $"{bytes} B";
        }
    }

}
