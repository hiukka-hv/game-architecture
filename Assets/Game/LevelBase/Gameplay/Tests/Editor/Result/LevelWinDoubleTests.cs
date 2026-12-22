using System;
using System.Collections.Generic;
using Game.Gameplay;
using Game.Rewards;
using NUnit.Framework;
using UnityArchitect.Systems.Logging;

namespace Game.Tests.Gameplay
{
    /// <summary>When the template's win double offers its rewarded ad.</summary>
    public sealed class LevelWinDoubleTests
    {
        private static readonly RewardItem[] Coins = { new RewardItem("coin", 25) };

        [Test]
        public void Allows_AWonPaidLevelFromTheFirstLevelOn()
        {
            LevelWinDouble rule = Create(firstLevel: 3);

            Assert.That(rule.Allows(Win(2)), Is.False);
            Assert.That(rule.Allows(Win(3)), Is.True);
            Assert.That(rule.Allows(new LevelOutcome("mode", 3, false, false, false, Coins)), Is.False);
            Assert.That(rule.Allows(new LevelOutcome("mode", 3, true, true, false)), Is.False);
        }

        [Test]
        public void Allows_NothingWithoutAPlacement()
        {
            Assert.That(Create(placement: string.Empty).Allows(Win(5)), Is.False);
        }

        [Test]
        public void Allows_TheRemoteFirstLevelOverTheConfiguredOne()
        {
            var remote = new Dictionary<string, long> { ["win_x2_first_level"] = 6 };
            LevelWinDouble rule = Create(firstLevel: 1, remote: remote);

            Assert.That(rule.Allows(Win(5)), Is.False);
            Assert.That(rule.Allows(Win(6)), Is.True);
        }

        [Test]
        public void IsOffered_NeedsRewardClaims_AndGrantIdIsPerAttempt()
        {
            Guid run = Guid.NewGuid();
            var outcome = new LevelOutcome("mode", 4, true, true, false, Coins, run);

            Assert.That(Create().IsOffered(outcome), Is.False);
            Assert.That(LevelWinDouble.GrantId(outcome),
                Is.EqualTo(LevelWinRewards.GrantId("mode", 4, run) + "_double"));
        }

        private static LevelOutcome Win(int level) => new LevelOutcome("mode", level, true, true, false, Coins);

        private static LevelWinDouble Create(string placement = "reward", int firstLevel = 1,
            Dictionary<string, long> remote = null) =>
            new LevelWinDouble(new LevelWinDoubleSettings(placement, "win_extra_reward", firstLevel,
                    "win_x2_first_level"),
                key => remote != null && remote.TryGetValue(key, out long value) ? value : (long?)null, null,
                new NullLogs());

        private sealed class NullLogs : ILogService
        {
            public ILogService ForSource(string source) => this;
            public bool IsEnabled(LogLevel level) => false;
            public void Log(LogLevel level, string message) { }
            public void Log(LogLevel level, string message, Exception exception) { }
        }
    }
}
