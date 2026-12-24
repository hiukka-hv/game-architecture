using System;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using UnityArchitect.Systems.LevelFlow;
using UnityEngine;

namespace Game.Gameplay
{
    public sealed partial class GameplayLevelFlow
    {
        private const int MaxWinSaveRetries = 2;
        private static readonly TimeSpan WinSaveRetryDelay = TimeSpan.FromSeconds(1);

        private int _outcomeVersion;

        public float WinDelay { get; set; }

        public float LoseDelay { get; set; }

        public Func<TimeSpan, Task> WaitOutcomeDelay { get; set; } = WaitGameTimeAsync;

        internal Func<TimeSpan, Task> WaitWinSaveRetry { get; set; } = WaitRealTimeAsync;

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

        private async Task<bool> SaveReportedWinAsync(Guid runId)
        {
            // Progress can be busy for a moment, and the player has already won.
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
