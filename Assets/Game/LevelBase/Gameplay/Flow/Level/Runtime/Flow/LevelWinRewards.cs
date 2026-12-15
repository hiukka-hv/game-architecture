using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Game.Rewards;

namespace Game.Gameplay
{
    /// <summary>
    /// Pays every won attempt's rewards, through the Rewards module: the grant id names the mode, the level and the
    /// attempt, so replaying a level pays again while a re-settled win of the same attempt pays nothing more. The settled outcome then carries what was paid, for the result
    /// popup. Without a Rewards service, or when paying fails, the outcome goes on unpaid.
    /// </summary>
    public sealed class LevelWinRewards
    {
        private readonly Func<RewardGrant, Task<bool>> _grant;
        private readonly Action<Exception> _failed;

        public LevelWinRewards(Func<RewardGrant, Task<bool>> grant, Action<Exception> failed = null)
        {
            _grant = grant;
            _failed = failed;
        }

        public static string GrantId(string modeId, int levelNumber, Guid runId) =>
            $"{RewardSource.LevelWin}_{modeId}_{levelNumber}_{runId:N}";

        public async Task<LevelOutcome> PayAsync(LevelOutcome outcome, IReadOnlyList<RewardItem> rewards)
        {
            if (outcome == null || !outcome.Won || rewards == null || rewards.Count == 0 || _grant == null)
            {
                return outcome;
            }

            try
            {
                var grant = new RewardGrant(GrantId(outcome.ModeId, outcome.LevelNumber, outcome.RunId), RewardSource.LevelWin,
                    rewards);
                return await _grant(grant) ? outcome.WithRewards(rewards) : outcome;
            }
            catch (Exception exception)
            {
                _failed?.Invoke(exception);
                return outcome;
            }
        }
    }
}
