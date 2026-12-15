using System.Threading.Tasks;
using Game.Persistent;
using Game.Rewards;
using Game.Tests.Persistent.IAP;
using NUnit.Framework;

namespace Game.Tests.Persistent.Advertising
{
    [Timeout(5000)]
    public sealed class AdRemovalRewardTests
    {
        private static readonly string[] Formats = { "banner", "interstitial" };

        private IAPPackTestWorld _world;

        [TearDown]
        public void TearDown() => _world?.Dispose();

        [Test]
        public async Task Granted_RemovesTheConfiguredFormats()
        {
            _world = await IAPPackTestWorld.CreateAsync();
            var removal = new AdRemoval();
            var sync = new AdRemovalProgressSync(removal, _world.Progress, Formats);
            await sync.InitializeAsync();
            Assert.That(removal.IsRemoved("banner"), Is.False);

            Assert.That(await _world.Rewards.GrantAsync(new RewardGrant("iap_order_1", RewardSource.Purchase,
                new[] { new RewardItem(AdRemovalReward.Kind, 1) })), Is.True);

            Assert.That(removal.IsRemovedByPurchase("banner"), Is.True);
            Assert.That(removal.IsRemovedByPurchase("interstitial"), Is.True);
            Assert.That(removal.IsRemoved("rewarded"), Is.False);
        }

        [Test]
        public async Task SavedReward_IsAppliedWhenTheSyncStarts()
        {
            _world = await IAPPackTestWorld.CreateAsync();
            await _world.Rewards.GrantAsync(new RewardGrant("iap_order_1", RewardSource.Purchase,
                new[] { new RewardItem(AdRemovalReward.Kind, 1) }));
            var removal = new AdRemoval();

            await new AdRemovalProgressSync(removal, _world.Progress, Formats).InitializeAsync();

            Assert.That(removal.IsRemovedByPurchase("banner"), Is.True);
        }

        [Test]
        public async Task FirstOpen_RaisesChangedSoSavedStateIsRead()
        {
            _world = await IAPPackTestWorld.CreateAsync(open: false);
            int changes = 0;
            _world.Progress.Changed += () => changes++;

            await _world.OpenAsync();

            Assert.That(changes, Is.EqualTo(1));
        }
    }
}
