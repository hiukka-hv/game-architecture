using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game.Persistent.IAP;
using NUnit.Framework;

namespace Game.Tests.Persistent.IAP
{
    // A pack another pack includes, such as a plain ad removal next to a bigger pack with it, leaves the offers once
    // the bigger pack was bought.
    public sealed class IAPPackReplacementTests
    {
        private IAPPackTestWorld _world;

        [TearDown]
        public void TearDown() => _world?.Dispose();

        [Test]
        public async Task APackReplacedByABoughtPack_IsNoLongerOffered()
        {
            _world = await IAPPackTestWorld.CreateAsync();
            IAPPack small = _world.Catalog.Packs.First(pack => pack.Id == "coins_small");
            IAPPack starter = _world.Catalog.Packs.First(pack => pack.Id == "starter");
            small.SetReplacedBy(starter);
            var changed = new List<string>();
            _world.Packs.Changed += pack => changed.Add(pack.Id);
            Assert.That(Offered(), Does.Contain("coins_small"));

            await _world.Processor().ProcessAsync(IAPPackTestWorld.Order("order-1", "starter"));

            Assert.That(Offered(), Does.Not.Contain("coins_small"));
            Assert.That(Offered(), Does.Contain("coins_large"), "packs it does not replace stay");
            Assert.That(changed, Does.Contain("coins_small"), "the replaced pack's rows refresh");
        }

        [Test]
        public async Task APackWhoseReplacementWasNotBought_StaysOffered()
        {
            _world = await IAPPackTestWorld.CreateAsync();
            IAPPack small = _world.Catalog.Packs.First(pack => pack.Id == "coins_small");
            small.SetReplacedBy(_world.Catalog.Packs.First(pack => pack.Id == "starter"));

            await _world.Processor().ProcessAsync(IAPPackTestWorld.Order("order-1", "coins_large"));

            Assert.That(Offered(), Does.Contain("coins_small"));
        }

        private IEnumerable<string> Offered() => _world.Packs.GetOffers().Select(offer => offer.Pack.Id);
    }
}
