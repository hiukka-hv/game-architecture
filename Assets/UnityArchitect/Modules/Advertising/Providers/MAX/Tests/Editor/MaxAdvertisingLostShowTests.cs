using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityArchitect.Systems.Advertising;

namespace UnityArchitect.Platforms.Unity.Advertising.MAX.Tests
{
    // A full-screen show whose close never arrived (the app came back from its launcher icon) ends as if closed.
    public sealed class MaxAdvertisingLostShowTests
    {
        private MaxAdvertisingGateway _gateway;
        private MaxAdvertisingPlacement _placement;

        [SetUp]
        public void SetUp()
        {
            var options = new Dictionary<string, MaxAdvertisingPlacementConfiguration>
            {
                ["placement"] = new MaxAdvertisingPlacementConfiguration("unit", "unit",
                    MaxAdvertisingPlacementOptions.Default()),
            };
            _gateway = new MaxAdvertisingGateway(options);
            var definition = new AdvertisingPlacementDefinition("placement", "interstitial",
                AdvertisingBehavior.Fullscreen, true, TimeSpan.Zero, 0);
            _placement = new MaxAdvertisingPlacement(definition, "unit", MaxAdvertisingPlacementOptions.Default())
            {
                Availability = AdvertisingAvailability.Showing,
            };
        }

        [TearDown]
        public void TearDown() => _gateway.Dispose();

        [Test]
        public void TheShowStillWaiting_EndsAsClosed()
        {
            MaxAdvertisingPendingShow show = Waiting("lost");

            Assert.That(_gateway.TryEndLostShowMainThread(show), Is.True);
            Assert.That(show.Completion.Task.IsCompleted, Is.True);
            Assert.That(show.Completion.Task.Result.Status, Is.EqualTo(AdvertisingShowStatus.Completed));
            Assert.That(PendingShow(), Is.Null, "the gateway can show the next ad");
            Assert.That(_gateway.TryEndLostShowMainThread(show), Is.False, "a late check finds it ended");
        }

        [Test]
        public void ARewardAlreadyEarned_IsKept()
        {
            MaxAdvertisingPendingShow show = Waiting("rewarded");
            show.RewardEarned = true;

            _gateway.TryEndLostShowMainThread(show);

            Assert.That(show.Completion.Task.Result.Status, Is.EqualTo(AdvertisingShowStatus.RewardEarned));
        }

        [Test]
        public void AShowThatAlreadyClosed_OrWasReplaced_IsLeftAlone()
        {
            MaxAdvertisingPendingShow closed = Waiting("closed");
            SetPendingShow(null);
            Assert.That(_gateway.TryEndLostShowMainThread(closed), Is.False);
            Assert.That(closed.Completion.Task.IsCompleted, Is.False);

            MaxAdvertisingPendingShow current = Waiting("current");
            Assert.That(_gateway.TryEndLostShowMainThread(closed), Is.False);
            Assert.That(current.Completion.Task.IsCompleted, Is.False);
            Assert.That(PendingShow(), Is.SameAs(current));
        }

        [Test]
        public void AnAdStillOverTheGame_KeepsItsShowUntilItsOwnClose()
        {
            var turns = new ConcurrentQueue<Action>();
            typeof(MaxAdvertisingGateway).GetField("_postToMainThread", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(_gateway, (Action<Action>)turns.Enqueue);
            MaxAdvertisingPendingShow show = Waiting("covered");
            Task check = _gateway.EndLostShowLaterAsync(show);

            // The game runs for a moment, then the ad covers it for longer than the grace.
            RunNextTurn(turns);
            Thread.Sleep(MaxAdvertisingGateway.LostShowGrace + TimeSpan.FromSeconds(1.5));
            RunNextTurn(turns);
            RunNextTurn(turns);
            Assert.That(show.Completion.Task.IsCompleted, Is.False, "the covered time does not end the show");

            // The ad's own close came in line behind it and ends the show; the check then finds nothing to do.
            SetPendingShow(null);
            RunNextTurn(turns);
            Assert.That(check.Wait(TimeSpan.FromSeconds(5)), Is.True);
            Assert.That(show.Completion.Task.IsCompleted, Is.False);
        }

        private static void RunNextTurn(ConcurrentQueue<Action> turns)
        {
            Action turn = null;
            Assert.That(SpinWait.SpinUntil(() => turns.TryDequeue(out turn), TimeSpan.FromSeconds(5)), Is.True);
            turn();
        }

        private MaxAdvertisingPendingShow Waiting(string requestId)
        {
            var show = new MaxAdvertisingPendingShow(new AdvertisingShowRequest(requestId, "placement"), _placement)
            {
                DispatchStarted = true,
            };
            SetPendingShow(show);
            return show;
        }

        private static FieldInfo PendingField() =>
            typeof(MaxAdvertisingGateway).GetField("_pendingShow", BindingFlags.Instance | BindingFlags.NonPublic);

        private void SetPendingShow(MaxAdvertisingPendingShow show) => PendingField().SetValue(_gateway, show);

        private object PendingShow() => PendingField().GetValue(_gateway);
    }
}
