using System.Threading.Tasks;
using Game.Persistent;
using NUnit.Framework;
using UnityEngine;

namespace Game.PlayerProgress.Tests
{
    public sealed class GamePlayerCloudAutoSaveTests
    {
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
