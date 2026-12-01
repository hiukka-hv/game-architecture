using System;
using System.Threading;
using System.Threading.Tasks;
using UnityArchitect.Systems.PlayerProgress;
using Game.Persistent;
using NUnit.Framework;
using UnityEngine;

namespace Game.PlayerProgress.Tests
{
    public sealed class GamePlayerCloudAutoSaveTests
    {
        private static GamePlayerCloudAutoSaveService Create(
            GamePlayerCloudProgressService service)
        {
            PlayerCloudAutoSaveConfig config = new PlayerCloudAutoSaveConfig();
            JsonUtility.FromJsonOverwrite("{\"isEnabled\":true,\"intervalSeconds\":5}", config);
            return new GamePlayerCloudAutoSaveService(service, config);
        }

        [Test]
        public async Task Tick_WhenReadTimesOut_OnlyRetriesAfterFreshObservation()
        {
            var fixture = await GamePlayerCloudProgressTests.Fixture.CreateAsync();
            var scheduler = Create(fixture.Service);
            try
            {
                await fixture.LoadAsync();
                await fixture.Context.SeedAsync(12);
                var healthy = fixture.Remote.Result;
                fixture.Remote.Result = new PlayerProgressCloudReadResult(fixture.Profile,
                    PlayerProgressCloudReadStatus.Timeout, Array.Empty<PlayerProgressCloudCandidate>());
                await scheduler.TickAsync();
                Assert.That(fixture.Remote.Writes, Is.Zero);
                Assert.That(fixture.Service.CanAutoRetryCheck, Is.True);

                fixture.Remote.Result = healthy;
                await scheduler.TickAsync();
                Assert.That(fixture.Remote.Writes, Is.EqualTo(1));
                Assert.That(fixture.Service.CanAutoRetryCheck, Is.False);
            }
            finally
            {
                await scheduler.CloseAsync();
                await fixture.DisposeAsync();
            }
        }

        [Test]
        public async Task Tick_WhenInvalidCloudData_DoesNotAutomaticallyRetry()
        {
            var fixture = await GamePlayerCloudProgressTests.Fixture.CreateAsync();
            var scheduler = Create(fixture.Service);
            try
            {
                await fixture.LoadAsync();
                await fixture.Context.SeedAsync(12);
                fixture.Remote.Result = new PlayerProgressCloudReadResult(fixture.Profile,
                    PlayerProgressCloudReadStatus.InvalidData, Array.Empty<PlayerProgressCloudCandidate>());
                await scheduler.TickAsync();
                int reads = fixture.Remote.Reads;
                Assert.That(fixture.Service.CanAutoRetryCheck, Is.False);
                await scheduler.TickAsync();
                Assert.That(fixture.Remote.Reads, Is.EqualTo(reads));
                Assert.That(fixture.Remote.Writes, Is.Zero);
            }
            finally
            {
                await scheduler.CloseAsync();
                await fixture.DisposeAsync();
            }
        }

        [Test]
        public async Task Close_WhenLoopRunning_IsIdempotentAndCannotRestart()
        {
            var fixture = await GamePlayerCloudProgressTests.Fixture.CreateAsync();
            var scheduler = Create(fixture.Service);
            try
            {
                scheduler.Start();
                scheduler.Start();
                Task first = scheduler.CloseAsync();
                Task second = scheduler.CloseAsync();
                Assert.That(second, Is.SameAs(first));
                await first;
                scheduler.Start();
                int reads = fixture.Remote.Reads;
                await scheduler.TickAsync();
                Assert.That(fixture.Remote.Reads, Is.EqualTo(reads));
            }
            finally
            {
                await scheduler.CloseAsync();
                await fixture.DisposeAsync();
            }
        }
        [Test]
        public async Task Close_WhenExplicitTickReenters_DrainsTickBeforeDisposal()
        {
            GamePlayerCloudProgressTests.Fixture fixture = await GamePlayerCloudProgressTests.Fixture.CreateAsync();
            GamePlayerCloudAutoSaveService scheduler = Create(fixture.Service);
            try
            {
                await fixture.LoadAsync();
                await fixture.Context.SeedAsync(12);
                Task close = null;
                bool completedInCallback = true;
                fixture.Remote.BeforeSend = () =>
                {
                    close = scheduler.CloseAsync();
                    completedInCallback = close.IsCompleted;
                };

                try
                {
                    await scheduler.TickAsync();
                }
                catch (OperationCanceledException)
                {
                }

                Assert.That(close, Is.Not.Null);
                await close;
                Assert.That(completedInCallback, Is.False);
                int reads = fixture.Remote.Reads;
                int writes = fixture.Remote.Writes;
                await scheduler.TickAsync();
                Assert.That(fixture.Remote.Reads, Is.EqualTo(reads));
                Assert.That(fixture.Remote.Writes, Is.EqualTo(writes));
            }
            finally
            {
                await scheduler.CloseAsync();
                await fixture.DisposeAsync();
            }
        }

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
