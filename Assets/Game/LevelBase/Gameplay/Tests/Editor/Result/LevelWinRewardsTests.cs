using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Game.Gameplay;
using Game.Rewards;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.Gameplay
{
    public sealed class LevelWinRewardsTests
    {
        private static readonly IReadOnlyList<RewardItem> Coins = new[] { new RewardItem("coin", 300) };

        [Test]
        public async Task TheGrant_CarriesThePlacement()
        {
            RewardGrant paid = null;
            var rewards = new LevelWinRewards(grant =>
            {
                paid = grant;
                return Task.FromResult(true);
            }, placement: "level_win");

            await rewards.PayAsync(Win(5, Guid.NewGuid()), Coins);

            Assert.That(paid.Placement, Is.EqualTo("level_win"));
        }

        [Test]
        public async Task EachWonAttempt_PaysOnce_ReplaysPayAgain_AndTheOutcomeCarriesWhatWasPaid()
        {
            var paid = new HashSet<string>();
            var grants = new List<RewardGrant>();
            var rewards = new LevelWinRewards(grant =>
            {
                grants.Add(grant);
                return Task.FromResult(paid.Add(grant.Id));
            });

            Guid attempt = Guid.NewGuid();
            LevelOutcome first = await rewards.PayAsync(Win(5, attempt), Coins);
            LevelOutcome again = await rewards.PayAsync(Win(5, attempt), Coins);
            LevelOutcome replay = await rewards.PayAsync(Win(5, Guid.NewGuid()), Coins);

            Assert.That(grants[0].Id, Is.EqualTo($"level_win_campaign_5_{attempt:N}"));
            Assert.That(grants[0].Source, Is.EqualTo(RewardSource.LevelWin));
            Assert.That(first.Rewards, Is.EqualTo(Coins));
            Assert.That(again.Rewards, Is.Empty, "the same attempt settled again pays nothing more");
            Assert.That(replay.Rewards, Is.EqualTo(Coins), "replaying a won level pays again");
            Assert.That(LevelResultPopupPresenter.RewardAmount(first), Is.EqualTo("300"));
            Assert.That(LevelResultPopupPresenter.RewardAmount(again), Is.Null);
        }

        [Test]
        public async Task ALossAModeWithoutRewardsOrNoRewardsService_PayNothing()
        {
            int calls = 0;
            var rewards = new LevelWinRewards(_ =>
            {
                calls++;
                return Task.FromResult(true);
            });

            Assert.That((await rewards.PayAsync(new LevelOutcome("campaign", 5, false, false, false), Coins)).Rewards,
                Is.Empty);
            Assert.That((await rewards.PayAsync(Win(5), new RewardItem[0])).Rewards, Is.Empty);
            Assert.That((await new LevelWinRewards(null).PayAsync(Win(5), Coins)).Rewards, Is.Empty);
            Assert.That(calls, Is.Zero);
        }

        [Test]
        public async Task AFailedPayment_IsReported_AndTheResultStillShows()
        {
            Exception reported = null;
            var rewards = new LevelWinRewards(_ => throw new InvalidOperationException("save failed"),
                exception => reported = exception);

            LevelOutcome outcome = await rewards.PayAsync(Win(5), Coins);

            Assert.That(outcome.Won, Is.True);
            Assert.That(outcome.Rewards, Is.Empty);
            Assert.That(reported, Is.TypeOf<InvalidOperationException>());
        }

        [Test]
        public void TheModeDefinition_ListsItsWinRewards()
        {
            var definition = ScriptableObject.CreateInstance<LevelModeDefinition>();
            try
            {
                Assert.That(definition.WinRewards, Is.Empty);
                typeof(LevelModeDefinition).GetField("winRewards",
                        System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                    .SetValue(definition, new List<LevelWinReward> { new LevelWinReward("coin", 300) });

                Assert.That(definition.WinRewards, Has.Count.EqualTo(1));
                Assert.That(definition.WinRewards[0].Kind, Is.EqualTo("coin"));
                Assert.That(definition.WinRewards[0].Amount, Is.EqualTo(300));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(definition);
            }
        }

        private static LevelOutcome Win(int level, Guid runId = default) =>
            new LevelOutcome("campaign", level, true, true, false, runId: runId);
    }
}
