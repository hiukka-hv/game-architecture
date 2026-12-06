using System;
using System.Threading.Tasks;
using UnityArchitect.Systems.LevelFlow;

namespace Game.Gameplay
{
    /// <summary>
    /// Raises <see cref="OutcomeSettled"/> once a win is saved or a loss is final, after the configured delay, so
    /// presenters show results only when the board's own feedback is done. A newer attempt cancels a pending one.
    /// </summary>
    public sealed partial class GameplayLevelFlow
    {
        private int _outcomeVersion;

        /// <summary>Seconds to wait after a win before raising the outcome.</summary>
        public float WinDelay { get; set; }

        /// <summary>Seconds to wait after a final loss before raising the outcome.</summary>
        public float LoseDelay { get; set; }

        public event Action<LevelOutcome> OutcomeSettled;

        private async Task<bool> ReportWinAndSettleAsync(Guid runId)
        {
            bool reported = await ReportWinAsync(runId);
            if (reported && State == LevelFlowState.Won)
            {
                _ = SettleAsync(true, WinDelay);
            }

            return reported;
        }

        private bool ReportLoseAndSettle(Guid runId)
        {
            bool reported = ReportLose(runId);
            if (reported && State == LevelFlowState.Lost)
            {
                _ = SettleAsync(false, LoseDelay);
            }

            return reported;
        }

        private async Task SettleAsync(bool won, float delay)
        {
            int version = ++_outcomeVersion;
            LevelRun run = Run;
            if (delay > 0f)
            {
                await Task.Delay(TimeSpan.FromSeconds(delay));
            }

            if (version != _outcomeVersion || run == null || !ReferenceEquals(run, Run))
            {
                return;
            }

            OutcomeSettled?.Invoke(new LevelOutcome(run.Selection.ModeId, run.Selection.Number, won, HasNext, CanSkip));
        }
    }
}
