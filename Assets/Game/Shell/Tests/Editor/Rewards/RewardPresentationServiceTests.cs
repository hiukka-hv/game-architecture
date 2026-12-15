using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Game.Rewards;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Game.Tests.Rewards
{
    public sealed class RewardPresentationServiceTests
    {
        private readonly List<Object> _created = new List<Object>();
        private RewardsConfig _config;

        [SetUp]
        public void SetUp()
        {
            _config = Track(ScriptableObject.CreateInstance<RewardsConfig>());
        }

        [TearDown]
        public void TearDown()
        {
            _created.ForEach(Object.DestroyImmediate);
            _created.Clear();
        }

        [Test]
        public async Task Present_HoldsTheItemThenTheStyleLandsIt_AndTheTargetEndsOnTheWholeAmount()
        {
            var style = new Style("fly") { LandFirst = 30 };
            var service = new RewardPresentationService(_config, new[] { style });
            Target target = Register(service, "coin");

            await service.PresentAsync(Request(100));

            Assert.That(target.Log, Is.EqualTo(new[] { "hold 100", "receive 30", "receive 70" }));
            Assert.That(target.Held, Is.Zero);
            Assert.That(style.Played, Is.EqualTo(new[] { "100 coin" }));
        }

        [Test]
        public async Task Present_PicksTheRequestedStyleOrFallsBackToTheDefault()
        {
            var fly = new Style("fly");
            var chest = new Style("chest");
            var service = new RewardPresentationService(_config, new IRewardPresentationStyle[] { fly, chest });
            Register(service, "coin");

            await service.PresentAsync(Request(5, "chest"));
            await service.PresentAsync(Request(6, "missing"));
            await service.PresentAsync(Request(7));

            Assert.That(chest.Played, Is.EqualTo(new[] { "5 coin" }));
            Assert.That(fly.Played, Is.EqualTo(new[] { "6 coin", "7 coin" }));
        }

        [Test]
        public void Present_WhenCancelled_StillEndsTheTargetOnTheRealBalance()
        {
            var style = new Style("fly") { Block = true };
            var service = new RewardPresentationService(_config, new[] { style });
            Target target = Register(service, "coin");
            using (var cancellation = new CancellationTokenSource())
            {
                UniTask play = service.PresentAsync(Request(40), cancellation.Token);
                Assert.That(target.Held, Is.EqualTo(40));
                cancellation.Cancel();
                Assert.ThrowsAsync<OperationCanceledException>(async () => await play);
            }

            Assert.That(target.Held, Is.Zero);
        }

        [Test]
        public async Task CurrencyWithoutATarget_WaitsAndPlaysOnceWhenOneAppears()
        {
            var style = new Style("fly");
            var service = new RewardPresentationService(_config, new[] { style });

            await service.PresentAsync(Request(25));
            await service.PresentAsync(new RewardPresentationRequest(new[] { new RewardItem("booster_hammer", 1) }));
            Assert.That(style.Played, Is.Empty);

            Target first = Register(service, "coin");
            Register(service, "coin");

            Assert.That(style.Played, Is.EqualTo(new[] { "25 coin" }), "The waiting coins play once.");
            Assert.That(first.Log, Is.EqualTo(new[] { "hold 25", "receive 25" }));
        }

        [Test]
        public async Task TheLatestTargetOnScreenReceives_AndALeaseRemovesIt()
        {
            var service = new RewardPresentationService(_config, new IRewardPresentationStyle[0]);
            Target menu = Register(service, "coin");
            var popup = new Target("coin", Anchor());
            IDisposable lease = service.Register(popup);

            await service.PresentAsync(Request(3));
            lease.Dispose();
            await service.PresentAsync(Request(4));

            Assert.That(popup.Log, Is.EqualTo(new[] { "hold 3", "receive 3" }));
            Assert.That(menu.Log, Is.EqualTo(new[] { "hold 4", "receive 4" }));
        }

        [Test]
        public async Task Reservation_HoldsEveryCounterUntilPresented_ThenOnlyThePopupCounterFlies()
        {
            var style = new Style("fly");
            var service = new RewardPresentationService(_config, new[] { style });
            Target menu = Register(service, "coin");

            RewardReservation reservation = service.Reserve(new[] { new RewardItem("coin", 50) });
            Target popup = Register(service, "coin");
            Assert.That(popup.Held, Is.EqualTo(50), "A counter that shows up later holds the reserved coins.");
            Assert.That(menu.Held, Is.EqualTo(50));

            await service.PresentAsync(new RewardPresentationRequest(reservation));

            Assert.That(popup.Log, Is.EqualTo(new[] { "hold 50", "receive 50" }), "Held once, landed once.");
            Assert.That(menu.Held, Is.Zero, "The covered counter shows the real balance.");
            Assert.That(style.Played, Is.EqualTo(new[] { "50 coin" }));
            Assert.That(reservation.IsHeld, Is.False);
            await service.PresentAsync(new RewardPresentationRequest(reservation));
            Assert.That(style.Played, Has.Count.EqualTo(1), "A reservation presents once.");
        }

        [Test]
        public void Reservation_DisposedUnpresented_ReleasesTheCounters()
        {
            var service = new RewardPresentationService(_config, new IRewardPresentationStyle[0]);
            Target menu = Register(service, "coin");

            service.Reserve(new[] { new RewardItem("coin", 9) }).Dispose();

            Assert.That(menu.Log, Is.EqualTo(new[] { "hold 9", "receive 9" }));
        }

        [TestCase(1, 1)]
        [TestCase(5, 3)]
        [TestCase(60, 6)]
        [TestCase(5000, 10)]
        public void FlyIconCount_FollowsTheAmountWithinTheLimits(long amount, int icons)
        {
            var settings = new FlyRewardPresentationSettings { minIcons = 3, maxIcons = 10, amountPerIcon = 10 };

            Assert.That(FlyRewardPresentationStyle.IconCount(amount, settings), Is.EqualTo(icons));
        }

        [Test]
        public void FlyShares_AddUpToTheAmount()
        {
            long total = 0;
            for (int index = 0; index < 7; index++)
            {
                total += FlyRewardPresentationStyle.ShareOf(100, 7, index);
            }

            Assert.That(total, Is.EqualTo(100));
        }

        private static RewardPresentationRequest Request(long coins, string style = null) =>
            new RewardPresentationRequest(new[] { new RewardItem("coin", coins) }, null, style);

        private Target Register(RewardPresentationService service, string kind)
        {
            var target = new Target(kind, Anchor());
            service.Register(target);
            return target;
        }

        private RectTransform Anchor() => Track(new GameObject("Anchor", typeof(RectTransform)))
            .GetComponent<RectTransform>();

        private T Track<T>(T created) where T : Object
        {
            _created.Add(created);
            return created;
        }

        private sealed class Style : IRewardPresentationStyle
        {
            public Style(string id)
            {
                Id = id;
            }

            public string Id { get; }
            public long LandFirst { get; set; }
            public bool Block { get; set; }
            public List<string> Played { get; } = new List<string>();

            public async UniTask PlayAsync(RewardPresentationContext context, CancellationToken cancellationToken)
            {
                Played.Add(context.Item.ToString());
                context.Receive(LandFirst);
                if (Block)
                {
                    await UniTask.Never(cancellationToken);
                }
            }
        }

        private sealed class Target : IRewardTarget
        {
            public Target(string kind, RectTransform anchor)
            {
                Kind = kind;
                Anchor = anchor;
            }

            public string Kind { get; }
            public RectTransform Anchor { get; }
            public long Held { get; private set; }
            public List<string> Log { get; } = new List<string>();

            public void Hold(long amount)
            {
                Held += amount;
                Log.Add($"hold {amount}");
            }

            public void Receive(long amount)
            {
                Held -= amount;
                Log.Add($"receive {amount}");
            }
        }
    }
}
