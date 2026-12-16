using System.Collections.Generic;
using System.Threading.Tasks;
using Game.Rewards;

namespace Game.Gameplay
{
    /// <summary>
    /// Pays a won attempt's rewards and returns the outcome with what was paid. A game may replace it from its own
    /// installer (<c>ReplaceSingleton&lt;ILevelWinRewards&gt;</c>).
    /// </summary>
    public interface ILevelWinRewards
    {
        Task<LevelOutcome> PayAsync(LevelOutcome outcome, IReadOnlyList<RewardItem> rewards);
    }
}
