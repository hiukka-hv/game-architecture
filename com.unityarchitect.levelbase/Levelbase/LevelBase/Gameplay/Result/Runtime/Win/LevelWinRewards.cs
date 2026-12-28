using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Game.Rewards;

namespace Game.Gameplay
{
    public sealed class LevelWinRewards : ILevelWinRewards
    {
        private readonly Func<RewardGrant, Task<bool>> _grant;
        private readonly Action<Exception> _failed;
        private readonly string _placement;

        public LevelWinRewards(Func<RewardGrant, Task<bool>> grant, Action<Exception> failed = null,
            string placement = null)
        {
            _placement = placement;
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
                var grant = new RewardGrant(GrantId(outcome.ModeId, outcome.LevelNumber, outcome.RunId),
                    RewardSource.LevelWin, rewards, _placement);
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
