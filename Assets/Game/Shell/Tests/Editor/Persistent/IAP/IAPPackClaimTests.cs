using System;
using System.Threading;
using System.Threading.Tasks;
using Game.Persistent.IAP;
using NUnit.Framework;
using UnityArchitect.Systems.IAP;

namespace Game.Tests.Persistent.IAP
{
    /// <summary>A non-consumable the store reports as owned waits for the player to claim it.</summary>
    public sealed class IAPPackClaimTests
    {
        private IAPPackTestWorld _world;

        [TearDown]
        public void TearDown() => _world?.Dispose();

        [Test]
        public async Task RestoredNonConsumable_IsNotPaid_AndIsOfferedAsAClaim()
        {
            _world = await IAPPackTestWorld.CreateAsync();
            var claims = new IAPPackClaims();
            IAPPackService packs = Packs(claims);

            IAPPurchaseProcessingResult result = await Processor(claims, IAPProductType.NonConsumable)
                .ProcessAsync(IAPPackTestWorld.Order("order-1", "starter", isRestored: true));

            Assert.That(result.Decision, Is.EqualTo(IAPPurchaseProcessingDecision.Fulfilled));
            Assert.That(_world.Wallet.BalanceOf("coin"), Is.Zero);
            Assert.That(claims.IsClaimable("starter"), Is.True);
            Assert.That(Offer(packs, "starter").IsClaimable, Is.True);
            packs.Dispose();
        }

        [Test]
        public async Task Claim_PaysOnceWithTheOrdersGrant_WithoutCallingTheStore()
        {
            _world = await IAPPackTestWorld.CreateAsync();
            var claims = new IAPPackClaims();
            IAPPackService packs = Packs(claims);
            await Processor(claims, IAPProductType.NonConsumable)
                .ProcessAsync(IAPPackTestWorld.Order("order-1", "starter", isRestored: true));
            var store = new Store();
            var purchases = new IAPPackPurchases(store, _world.Catalog, null, claims, _world.Rewards);

            IAPPurchaseResult claimed = await purchases.PurchaseAsync("starter");

            Assert.That(claimed.Status, Is.EqualTo(IAPPurchaseStatus.Succeeded));
            Assert.That(claimed.IsRestored, Is.True);
            Assert.That(store.Purchases, Is.Zero);
            Assert.That(_world.Wallet.BalanceOf("coin"), Is.EqualTo(300));
            Assert.That(_world.Rewards.WasGranted(IAPPackPurchaseProcessor.GrantPrefix + "order-1"), Is.True);
            Assert.That(claims.IsClaimable("starter"), Is.False);
            Assert.That(packs.GetOffers(), Has.None.Matches<IAPPackOffer>(offer => offer.Pack.Id == "starter"));
            packs.Dispose();
        }

        [Test]
        public async Task RestoredNonConsumableAlreadyPaid_IsNotOfferedAgain()
        {
            _world = await IAPPackTestWorld.CreateAsync();
            var claims = new IAPPackClaims();
            await _world.Processor().ProcessAsync(IAPPackTestWorld.Order("order-1", "starter"));

            await Processor(claims, IAPProductType.NonConsumable)
                .ProcessAsync(IAPPackTestWorld.Order("order-1", "starter", isRestored: true));

            Assert.That(claims.IsClaimable("starter"), Is.False);
            Assert.That(_world.Wallet.BalanceOf("coin"), Is.EqualTo(300));
        }

        [Test]
        public async Task RestoredConsumable_IsStillPaidAtOnce()
        {
            _world = await IAPPackTestWorld.CreateAsync();
            var claims = new IAPPackClaims();

            await Processor(claims, IAPProductType.Consumable)
                .ProcessAsync(IAPPackTestWorld.Order("order-1", "coins_small", isRestored: true));

            Assert.That(claims.IsClaimable("coins_small"), Is.False);
            Assert.That(_world.Wallet.BalanceOf("coin"), Is.EqualTo(100));
        }

        [Test]
        public async Task Fulfillments_RaiseOncePerNewPaidOrder_NotForRestoredOrReplayed()
        {
            _world = await IAPPackTestWorld.CreateAsync();
            var fulfillments = new IAPPackFulfillments();
            int raised = 0;
            fulfillments.Fulfilled += _ => raised++;
            var processor = new IAPPackPurchaseProcessor(_world.Catalog, _world.Rewards, null, null, null,
                fulfillments);

            await processor.ProcessAsync(IAPPackTestWorld.Order("order-1", "coins_small"));
            await processor.ProcessAsync(IAPPackTestWorld.Order("order-1", "coins_small"));
            await processor.ProcessAsync(IAPPackTestWorld.Order("order-2", "coins_small", isRestored: true));

            Assert.That(raised, Is.EqualTo(1));
            Assert.That(_world.Wallet.BalanceOf("coin"), Is.EqualTo(200));
        }

        [Test]
        public void TrackingOrderId_IsGooglePlaysOrderId_ElseTheOrderIdCutToTheLimit()
        {
            string token = new string('t', 150);
            var google = new IAPPurchaseOrder(token, "x", new[] { "coins_small" }, "GooglePlay",
                "{\"Payload\":\"{\\\"json\\\":\\\"{\\\\\\\"orderId\\\\\\\":\\\\\\\"GPA.3312-4556-7788-12345\\\\\\\"}\\\"}\"}",
                null, false, true);
            var other = new IAPPurchaseOrder(token, "x", new[] { "coins_small" }, "GooglePlay", "{}", null, false,
                true);

            Assert.That(IAPStoreOrderIds.TrackingIdOf(google), Is.EqualTo("GPA.3312-4556-7788-12345"));
            Assert.That(IAPStoreOrderIds.TrackingIdOf(other), Has.Length.EqualTo(IAPStoreOrderIds.MaximumLength));
        }

        private IAPPackPurchaseProcessor Processor(IAPPackClaims claims, IAPProductType type) =>
            new IAPPackPurchaseProcessor(_world.Catalog, _world.Rewards, null, claims, _ => type);

        private IAPPackService Packs(IAPPackClaims claims) =>
            new IAPPackService(_world.Catalog, _world.Progress, _world.Clock, _world.Rewards, claims);

        private static IAPPackOffer Offer(IAPPackService packs, string packId)
        {
            foreach (IAPPackOffer offer in packs.GetOffers())
            {
                if (offer.Pack.Id == packId)
                {
                    return offer;
                }
            }

            throw new AssertionException($"No offer for {packId}.");
        }

        private sealed class Store : IIAPService
        {
            public int Purchases { get; private set; }
            public IAPServiceSnapshot Current => null;
            public event Action<IAPServiceSnapshot> Changed { add { } remove { } }
            public event Action<IAPPurchaseResult> PurchaseCompleted { add { } remove { } }
            public Task InitializeAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
            public Task<IAPRestoreResult> RestoreAsync(CancellationToken cancellationToken = default) =>
                Task.FromResult(new IAPRestoreResult(true));
            public Task RetryPendingAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

            public Task<IAPPurchaseResult> PurchaseAsync(string productId, CancellationToken cancellationToken = default)
            {
                Purchases++;
                return Task.FromResult(new IAPPurchaseResult(IAPPurchaseStatus.Failed, productId));
            }
        }
    }
}
