using System;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using UnityArchitect.Systems.LevelFlow;
using UnityEngine;

namespace Game.Gameplay
{
    /// <summary>
    /// Raises <see cref="OutcomeSettled"/> once a win is saved or a loss is final, after the configured delay, so
    /// presenters show results only when the board's own feedback is done. The delay runs on game time, so it follows
    /// the time scale and stops while paused. A newer attempt cancels a pending one.
    /// </summary>
    public sealed partial class GameplayLevelFlow
    {
        private const int MaxWinSaveRetries = 2;
        private static readonly TimeSpan WinSaveRetryDelay = TimeSpan.FromSeconds(1);

        private int _outcomeVersion;

        /// <summary>Seconds to wait after a win before raising the outcome.</summary>
        public float WinDelay { get; set; }

        /// <summary>Seconds to wait after a final loss before raising the outcome.</summary>
        public float LoseDelay { get; set; }

        /// <summary>Waits out an outcome delay; game time by default, replaceable for tests.</summary>
        public Func<TimeSpan, Task> WaitOutcomeDelay { get; set; } = WaitGameTimeAsync;

        internal Func<TimeSpan, Task> WaitWinSaveRetry { get; set; } = WaitRealTimeAsync;

        /// <summary>
        /// Pays a won outcome as soon as the win is saved, before the delay, so leaving or retrying during the delay
        /// keeps what was earned. The settled outcome carries what this returns.
        /// </summary>
        public Func<LevelOutcome, Task<LevelOutcome>> PayOutcome { get; set; }

        public event Action<LevelOutcome> OutcomeSettled;

        private async Task<bool> ReportWinAndSettleAsync(Guid runId)
        {
            bool reported = await SaveReportedWinAsync(runId);
            if (reported)
            {
                RaiseEnded(LevelResult.Win);
            }

            if (reported && State == LevelFlowState.Won)
            {
                _ = SettleAsync(true, WinDelay);
            }

            return reported;
        }

        // Progress can be busy for a moment, and the player has already won: try again before giving up.
        private async Task<bool> SaveReportedWinAsync(Guid runId)
        {
            for (int retry = 0; ; retry++)
            {
                try
                {
                    return retry == 0 ? await ReportWinAsync(runId) : await RetryWinSaveAsync();
                }
                catch (Exception exception) when (!(exception is OperationCanceledException) &&
                    retry < MaxWinSaveRetries && IsWinUnsaved(runId))
                {
                    Debug.LogWarning($"Saving a won level failed; trying again. {exception.Message}");
                }

                await WaitWinSaveRetry(WinSaveRetryDelay);
                if (!IsWinUnsaved(runId))
                {
                    return false;
                }
            }
        }

        private bool IsWinUnsaved(Guid runId) =>
            State == LevelFlowState.WinPendingSave && Run != null && Run.Id == runId;

        private bool ReportLoseAndSettle(Guid runId)
        {
            bool reported = ReportLose(runId);
            if (reported && State == LevelFlowState.Lost)
            {
                RaiseEnded(LevelResult.Lose);
                _ = SettleAsync(false, LoseDelay);
            }

            return reported;
        }

        private Task<bool> ReviveRunAsync(Guid runId)
        {
            return Run != null && Run.Id == runId ? ReviveAsync() : Task.FromResult(false);
        }

        private bool DeclineReviveAndSettle(Guid runId)
        {
            if (Run == null || Run.Id != runId || !DeclineRevive())
            {
                return false;
            }

            RaiseEnded(LevelResult.Lose);
            _ = SettleAsync(false, LoseDelay);
            return true;
        }

        private async Task SettleAsync(bool won, float delay)
        {
            int version = ++_outcomeVersion;
            LevelRun run = Run;
            var outcome = new LevelOutcome(run.Selection.ModeId, run.Selection.Number, won, HasNext, CanSkip,
                runId: run.Id);
            Task<LevelOutcome> paid = won && PayOutcome != null ? PayOutcome(outcome) : Task.FromResult(outcome);
            if (delay > 0f)
            {
                await WaitOutcomeDelay(TimeSpan.FromSeconds(delay));
            }

            outcome = await paid;
            if (version != _outcomeVersion || !ReferenceEquals(run, Run))
            {
                return;
            }

            OutcomeSettled?.Invoke(outcome);
        }

        private static Task WaitGameTimeAsync(TimeSpan delay) =>
            UniTask.Delay(delay, DelayType.DeltaTime).AsTask();

        private static Task WaitRealTimeAsync(TimeSpan delay) =>
            UniTask.Delay(delay, DelayType.UnscaledDeltaTime).AsTask();
    }
}
