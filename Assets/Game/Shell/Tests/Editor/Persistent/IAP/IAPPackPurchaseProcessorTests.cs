using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game.Persistent.IAP;
using Game.Rewards;
using NUnit.Framework;
using UnityArchitect.Systems.IAP;

namespace Game.Tests.Persistent.IAP
{
    [Timeout(5000)]
    public sealed class IAPPackPurchaseProcessorTests
    {
        private IAPPackTestWorld _world;

        [TearDown]
        public void TearDown()
        {
            _world?.Dispose();
            _world = null;
        }

        [Test]
        public async Task Process_GrantsThePackRewardsAndCountsThePurchase()
        {
            _world = await IAPPackTestWorld.CreateAsync();

            IAPPurchaseProcessingResult result =
                await _world.Processor().ProcessAsync(IAPPackTestWorld.Order("order-1", "starter"));

            Assert.That(result.Decision, Is.EqualTo(IAPPurchaseProcessingDecision.Fulfilled));
            Assert.That(_world.Wallet.BalanceOf("coin"), Is.EqualTo(300));
            Assert.That(_world.Wallet.BalanceOf("gem"), Is.EqualTo(5));
            Assert.That(_world.Packs.PurchasesOf("starter"), Is.EqualTo(1));
        }

        [Test]
        public async Task Process_TheSameOrderAgain_FulfillsWithoutPayingTwice()
        {
            _world = await IAPPackTestWorld.CreateAsync();
            IAPPackPurchaseProcessor processor = _world.Processor();

            await processor.ProcessAsync(IAPPackTestWorld.Order("order-1", "coins_small"));
            IAPPurchaseProcessingResult again =
                await processor.ProcessAsync(IAPPackTestWorld.Order("order-1", "coins_small"));

            Assert.That(again.Decision, Is.EqualTo(IAPPurchaseProcessingDecision.Fulfilled));
            Assert.That(_world.Wallet.BalanceOf("coin"), Is.EqualTo(100));
            Assert.That(_world.Packs.PurchasesOf("coins_small"), Is.EqualTo(1));
        }

        [Test]
        public async Task Process_TheSaleProduct_GrantsItsPack()
        {
            _world = await IAPPackTestWorld.CreateAsync();

            await _world.Processor().ProcessAsync(IAPPackTestWorld.Order("order-1", "coins_large_sale"));

            Assert.That(_world.Wallet.BalanceOf("coin"), Is.EqualTo(1000));
            Assert.That(_world.Packs.PurchasesOf("coins_large"), Is.EqualTo(1));
        }

        [Test]
        public async Task Process_AProductNoPackSells_IsRejected()
        {
            _world = await IAPPackTestWorld.CreateAsync();

            IAPPurchaseProcessingResult result =
                await _world.Processor().ProcessAsync(IAPPackTestWorld.Order("order-1", "unknown"));

            Assert.That(result.Decision, Is.EqualTo(IAPPurchaseProcessingDecision.Rejected));
            Assert.That(_world.Wallet.BalanceOf("coin"), Is.Zero);
        }

        [Test]
        public async Task Process_SeveralProductsInOneOrder_IsRejected()
        {
            _world = await IAPPackTestWorld.CreateAsync();
            var order = new IAPPurchaseOrder("order-1", "t", new[] { "coins_small", "starter" }, "test", "receipt",
                null, false, true);

            IAPPurchaseProcessingResult result = await _world.Processor().ProcessAsync(order);

            Assert.That(result.Decision, Is.EqualTo(IAPPurchaseProcessingDecision.Rejected));
        }

        [Test]
        public async Task Process_WhenProgressCannotBeSaved_DefersTheOrder()
        {
            _world = await IAPPackTestWorld.CreateAsync(open: false);

            IAPPurchaseProcessingResult result =
                await _world.Processor().ProcessAsync(IAPPackTestWorld.Order("order-1", "coins_small"));

            Assert.That(result.Decision, Is.EqualTo(IAPPurchaseProcessingDecision.Deferred));
        }

        [Test]
        public async Task Offers_ALimitedPackBought_IsSoldOutAndAnnounced()
        {
            _world = await IAPPackTestWorld.CreateAsync();
            var changed = new List<IAPPack>();
            _world.Packs.Changed += changed.Add;

            await _world.Processor().ProcessAsync(IAPPackTestWorld.Order("order-1", "starter"));

            Assert.That(_world.Packs.GetOffers().Select(offer => offer.Pack.Id), Has.No.Member("starter"));
            Assert.That(changed.Select(pack => pack.Id), Is.EqualTo(new[] { "starter" }));
        }

        [Test]
        public async Task Offers_DuringTheSale_SellTheSaleProduct()
        {
            _world = await IAPPackTestWorld.CreateAsync();
            _world.Clock.UtcNow = IAPPackTestWorld.SaleTime;

            IAPPackOffer onSale = _world.Packs.GetOffers().Single(offer => offer.Pack.Id == "coins_large");
            _world.Clock.UtcNow = IAPPackTestWorld.SaleTime.AddDays(2);
            IAPPackOffer afterSale = _world.Packs.GetOffers().Single(offer => offer.Pack.Id == "coins_large");

            Assert.That(onSale.ProductId, Is.EqualTo("coins_large_sale"));
            Assert.That(onSale.OriginalProductId, Is.EqualTo("coins_large"));
            Assert.That(onSale.SaleEnds, Is.EqualTo(new DateTimeOffset(2026, 12, 21, 0, 0, 0, TimeSpan.Zero)));
            Assert.That(afterSale.ProductId, Is.EqualTo("coins_large"));
            Assert.That(afterSale.IsOnSale, Is.False);
        }

        [Test]
        public void Catalog_AProductInTwoPacks_IsInvalid()
        {
            IAPPack first = IAPPack.Create("first", "shared", 0, new[] { new RewardEntry("coin", 1) });
            IAPPack second = IAPPack.Create("second", "other", 0, new[] { new RewardEntry("coin", 1) }, "shared",
                "2026-12-20 00:00", "2026-12-21 00:00");
            IAPPackCatalog catalog = IAPPackCatalog.Create(first, second);
            try
            {
                Assert.That(catalog.Validate, Throws.InvalidOperationException.With.Message.Contains("shared"));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(first);
                UnityEngine.Object.DestroyImmediate(second);
                UnityEngine.Object.DestroyImmediate(catalog);
            }
        }

        [Test]
        public void Pack_ASaleThatEndsBeforeItStarts_IsInvalid()
        {
            IAPPack pack = IAPPack.Create("coins", "coins", 0, new[] { new RewardEntry("coin", 1) }, "coins_sale",
                "2026-12-21 00:00", "2026-12-20 00:00");
            try
            {
                Assert.That(pack.Validate, Throws.InvalidOperationException);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(pack);
            }
        }
    }
}
