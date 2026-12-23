using System;
using System.Collections.Generic;
using Game.Rewards;

namespace Game.Gameplay
{
    /// <summary>
    /// A settled attempt, raised after the mode's win or lose delay: what result to show, which commands apply and
    /// the rewards the win just gave. Immutable.
    /// </summary>
    public sealed class LevelOutcome
    {
        private static readonly IReadOnlyList<RewardItem> NoRewards = new RewardItem[0];

        public LevelOutcome(string modeId, int levelNumber, bool won, bool hasNext, bool canSkip,
            IReadOnlyList<RewardItem> rewards = null, Guid runId = default)
        {
            RunId = runId;
            ModeId = modeId;
            LevelNumber = levelNumber;
            Won = won;
            HasNext = hasNext;
            CanSkip = canSkip;
            Rewards = rewards ?? NoRewards;
        }

        /// <summary>The attempt that settled; each attempt's win pays its own rewards.</summary>
        public Guid RunId { get; }

        public string ModeId { get; }
        public int LevelNumber { get; }
        public bool Won { get; }
        public bool HasNext { get; }
        public bool CanSkip { get; }

        /// <summary>What this win gave; empty for a loss, a mode without rewards or an attempt already paid.</summary>
        public IReadOnlyList<RewardItem> Rewards { get; }

        public LevelOutcome WithRewards(IReadOnlyList<RewardItem> rewards) =>
            new LevelOutcome(ModeId, LevelNumber, Won, HasNext, CanSkip, rewards, RunId);
    }
}
