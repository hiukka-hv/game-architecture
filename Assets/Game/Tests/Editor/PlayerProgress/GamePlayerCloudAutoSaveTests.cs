using System.Threading.Tasks;
using Game.Persistent;
using NUnit.Framework;
using UnityEngine;

namespace Game.PlayerProgress.Tests
{
    public sealed class GamePlayerCloudAutoSaveTests
    {
        [Test]
        public async Task Tick_WhenSameRevisionExceedsCapacity_DoesNotRepeatUntilDataChanges()
        {
            GamePlayerCloudProgressTests.Fixture fixture = await GamePlayerCloudProgressTests.Fixture.CreateAsync();
            try
            {
                await fixture.LoadAsync();
                await fixture.Context.SeedAsync(12);
                fixture.Remote.RejectCapacity = true;
                PlayerCloudAutoSaveConfig config = new PlayerCloudAutoSaveConfig();
                JsonUtility.FromJsonOverwrite("{\"isEnabled\":true}", config);
                GamePlayerCloudAutoSaveService scheduler = new GamePlayerCloudAutoSaveService(fixture.Service, config);
                await scheduler.TickAsync();
                await scheduler.TickAsync();
                await scheduler.TickAsync();
                Assert.That(fixture.Remote.Encodes, Is.EqualTo(1));
                Assert.That(fixture.Remote.Writes, Is.Zero);
                await fixture.Context.SeedAsync(13);
                fixture.Remote.RejectCapacity = false;
                await scheduler.TickAsync();
                Assert.That(fixture.Remote.Writes, Is.EqualTo(1));
                await scheduler.CloseAsync();
            }
            finally
            {
                await fixture.DisposeAsync();
            }
        }

        [TestCase(false, true, false)]
        [TestCase(true, false, false)]
        [TestCase(true, true, false)]
        [TestCase(true, true, true)]
        public async Task Tick_WhenConfigAndConsentVary_WritesOnlyAcceptedDirtyProfile(
            bool enabled, bool accepted, bool changed)
        {
            GamePlayerCloudProgressTests.Fixture fixture = await GamePlayerCloudProgressTests.Fixture.CreateAsync();
            try
            {
                PlayerCloudAutoSaveConfig config = new PlayerCloudAutoSaveConfig();
                JsonUtility.FromJsonOverwrite("{\"isEnabled\":" + (enabled ? "true" : "false") + "}", config);
                if (accepted)
                {
                    await fixture.LoadAsync();
                }
                else
                {
                    await fixture.Service.CheckAsync();
                    await fixture.Service.DeferAsync();
                }
                if (changed)
                {
                    await fixture.Context.SeedAsync(12);
                }
                GamePlayerCloudAutoSaveService scheduler = new GamePlayerCloudAutoSaveService(fixture.Service, config);
                await scheduler.TickAsync();
                Assert.That(fixture.Remote.Writes, Is.EqualTo(enabled && accepted && changed ? 1 : 0));
                await scheduler.CloseAsync();
            }
            finally
            {
                await fixture.DisposeAsync();
            }
        }
    }
}
