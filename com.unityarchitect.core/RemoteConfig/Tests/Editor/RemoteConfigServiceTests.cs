using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityArchitect.Systems.Save;

namespace UnityArchitect.Systems.RemoteConfig.Tests
{
    [TestFixture]
    [Property("UnityArchitect.NUnitContract", "ContextFree")]
    public sealed class RemoteConfigServiceTests
    {
        [Test]
        public async Task Override_WhenFetching_RemainsEffectiveWithoutPollutingCache()
        {
            InMemorySaveService save = new InMemorySaveService();
            IReadOnlyDictionary<string, RemoteConfigValue> defaults =
                Values(("lives", RemoteConfigValue.FromInteger(3)));
            using RemoteConfigService service = new RemoteConfigService(save, defaults, "test",
                new StaticSource(Values(("lives", RemoteConfigValue.FromInteger(5)))));
            await service.SetOverrideAsync("lives", RemoteConfigValue.FromInteger(10));
            await service.RefreshAsync();
            Assert.That(service.Current.GetInteger("lives"), Is.EqualTo(10));
            Assert.That(service.BaseSnapshot.GetInteger("lives"), Is.EqualTo(5));
            Assert.That(service.IsOverridden("lives"), Is.True);
            using RemoteConfigService reader = new RemoteConfigService(save, defaults, "test");
            Assert.That((await reader.RefreshAsync()).GetInteger("lives"), Is.EqualTo(5));
            await service.ClearOverrideAsync("lives");
            Assert.That(service.Current.GetInteger("lives"), Is.EqualTo(5));
            Assert.That(service.IsOverridden("lives"), Is.False);
        }

        [Test]
        public async Task Override_WhenInvalidOrCanceled_DoesNotMutateState()
        {
            using RemoteConfigService service = new RemoteConfigService(new InMemorySaveService(),
                Values(("lives", RemoteConfigValue.FromInteger(3))), "test");
            Assert.Throws<ArgumentException>(() =>
                service.SetOverrideAsync("lives", RemoteConfigValue.FromBoolean(true)));
            Assert.Throws<ArgumentException>(() =>
                service.SetOverrideAsync("unknown", RemoteConfigValue.FromInteger(10)));
            using CancellationTokenSource source = new CancellationTokenSource();
            source.Cancel();
            try
            {
                await service.SetOverrideAsync("lives", RemoteConfigValue.FromInteger(10), source.Token);
                Assert.Fail("Canceled override must not succeed.");
            }
            catch (OperationCanceledException)
            {
            }
            Assert.That(service.Current.GetInteger("lives"), Is.EqualTo(3));
            Assert.That(service.IsOverridden("lives"), Is.False);
        }

        [Test]
        public async Task RemotePayloadUsesDeclaredSchemaAndDefaults()
        {
            var save = new InMemorySaveService();
            var source = new StaticSource(
                Values(
                    ("enabled", RemoteConfigValue.FromBoolean(true)),
                    ("unknown", RemoteConfigValue.FromString("ignored"))));
            var applier = new RecordingApplier();
            using var service = new RemoteConfigService(
                save,
                Values(("enabled", RemoteConfigValue.FromBoolean(false)), ("lives", RemoteConfigValue.FromInteger(3))),
                "remote-config-test",
                source,
                applier);
            int changed = 0;
            service.Changed += _ => changed++;

            RemoteConfigSnapshot snapshot = await service.RefreshAsync();

            Assert.That(snapshot.Origin, Is.EqualTo(RemoteConfigOrigin.Remote));
            Assert.That(snapshot.GetBoolean("enabled"), Is.True);
            Assert.That(snapshot.GetInteger("lives"), Is.EqualTo(3));
            Assert.That(snapshot.TryGetValue("unknown", out _), Is.False);
            Assert.That(applier.ApplyCount, Is.EqualTo(1));
            Assert.That(changed, Is.EqualTo(1));
        }

        [Test]
        public async Task CacheIsReconciledWhenSchemaChanges()
        {
            var save = new InMemorySaveService();
            using (var writer = new RemoteConfigService(
                       save,
                       Values(
                           ("mode", RemoteConfigValue.FromString("local")),
                           ("removed", RemoteConfigValue.FromBoolean(false))),
                       "remote-config-test",
                       new StaticSource(
                           Values(
                               ("mode", RemoteConfigValue.FromString("live")),
                               ("removed", RemoteConfigValue.FromBoolean(true))))))
            {
                await writer.RefreshAsync();
            }

            using var reader = new RemoteConfigService(
                save,
                Values(("mode", RemoteConfigValue.FromBoolean(false)), ("added", RemoteConfigValue.FromInteger(7))),
                "remote-config-test");

            RemoteConfigSnapshot snapshot = await reader.RefreshAsync();

            Assert.That(snapshot.Origin, Is.EqualTo(RemoteConfigOrigin.Cache));
            Assert.That(snapshot.GetBoolean("mode"), Is.False);
            Assert.That(snapshot.GetInteger("added"), Is.EqualTo(7));
            Assert.That(snapshot.TryGetValue("removed", out _), Is.False);
            StringAssert.Contains("ignored", reader.LastError);
        }

        [Test]
        public async Task ProviderTypeMismatchKeepsThatDefaultAndTheOtherNewValues()
        {
            using var service = new RemoteConfigService(new InMemorySaveService(),
                Values(("enabled", RemoteConfigValue.FromBoolean(false)), ("lives", RemoteConfigValue.FromInteger(3))),
                "remote-config-test", new StaticSource(Values(
                    ("enabled", RemoteConfigValue.FromString("yes")), ("lives", RemoteConfigValue.FromInteger(5)))));

            await service.RefreshAsync();

            Assert.That(service.Current.Origin, Is.EqualTo(RemoteConfigOrigin.Remote));
            Assert.That(service.Current.GetBoolean("enabled"), Is.False);
            Assert.That(service.Current.GetInteger("lives"), Is.EqualTo(5));
            StringAssert.Contains("'enabled'", service.LastError);
        }

        [Test]
        public async Task IdenticalValuesDoNotNotifyButReapplyOutputs()
        {
            var applier = new RecordingApplier();
            using var service = new RemoteConfigService(
                new InMemorySaveService(),
                Values(("enabled", RemoteConfigValue.FromBoolean(true))),
                "remote-config-test",
                new StaticSource(Values(("enabled", RemoteConfigValue.FromBoolean(true)))),
                applier);
            int changed = 0;
            service.Changed += _ => changed++;

            RemoteConfigSnapshot snapshot = await service.RefreshAsync();

            Assert.That(snapshot.Origin, Is.EqualTo(RemoteConfigOrigin.Remote));
            Assert.That(applier.ApplyCount, Is.EqualTo(1));
            Assert.That(changed, Is.Zero);
        }

        [Test]
        public void TypedGettersReportMissingAndMismatchedKeys()
        {
            var snapshot = new RemoteConfigSnapshot(
                Values(
                    ("title", RemoteConfigValue.FromString("Puzzle")),
                    ("layout", RemoteConfigValue.FromJson(
                        "{ \"columns\": 3 }"))),
                RemoteConfigOrigin.Defaults,
                DateTimeOffset.MinValue);

            Assert.That(snapshot.GetString("title"), Is.EqualTo("Puzzle"));
            Assert.That(
                snapshot.GetJson("layout"),
                Is.EqualTo("{\"columns\":3}"));
            Assert.Throws<KeyNotFoundException>(() => snapshot.GetString("missing"));
            Assert.Throws<InvalidOperationException>(() => snapshot.GetBoolean("title"));
        }

        [Test]
        public async Task JsonRoundTripsThroughPersistedCache()
        {
            var save = new InMemorySaveService();
            using (var writer = new RemoteConfigService(
                       save,
                       Values((
                           "layout",
                           RemoteConfigValue.FromJson("{}"))),
                       "remote-config-json-test",
                       new StaticSource(
                           Values((
                               "layout",
                               RemoteConfigValue.FromJson(
                                   "{ \"columns\": 4 }"))))))
            {
                await writer.RefreshAsync();
            }

            using var reader = new RemoteConfigService(
                save,
                Values((
                    "layout",
                    RemoteConfigValue.FromJson("{}"))),
                "remote-config-json-test");

            RemoteConfigSnapshot snapshot = await reader.RefreshAsync();

            Assert.That(snapshot.Origin, Is.EqualTo(RemoteConfigOrigin.Cache));
            Assert.That(
                snapshot.GetJson("layout"),
                Is.EqualTo("{\"columns\":4}"));
        }

        [Test]
        public async Task DisabledCacheRefreshesWithoutSaveService()
        {
            using var service = new RemoteConfigService(
                null,
                Values(("enabled", RemoteConfigValue.FromBoolean(false))),
                string.Empty,
                new StaticSource(Values(("enabled", RemoteConfigValue.FromBoolean(true)))),
                null,
                false);

            RemoteConfigSnapshot snapshot = await service.RefreshAsync();

            Assert.That(snapshot.Origin, Is.EqualTo(RemoteConfigOrigin.Remote));
            Assert.That(snapshot.GetBoolean("enabled"), Is.True);
            Assert.That(service.LastError, Is.Null);
        }

        [Test]
        public void JsonRejectsInvalidInputBeforeCreatingValue()
        {
            Assert.Throws<ArgumentException>(
                () => RemoteConfigValue.FromJson("{ invalid"));
        }

        [Test]
        public void DisposeCancelsAnActiveRefreshWithoutCommitting()
        {
            using var service = new RemoteConfigService(
                new InMemorySaveService(),
                Values(("enabled", RemoteConfigValue.FromBoolean(false))),
                "remote-config-test",
                new NeverCompletingSource());

            Task refresh = service.RefreshAsync();
            service.Dispose();

            Assert.CatchAsync<OperationCanceledException>(async () => await refresh.ConfigureAwait(false));
            Assert.That(service.Current.Origin, Is.EqualTo(RemoteConfigOrigin.Defaults));
        }

        [TestCase(1)]
        [TestCase(2)]
        public async Task Refresh_WhenApplicationRecovers_NotifiesOnceAfterOutputs(int failures)
        {
            ControlledApplier applier = new ControlledApplier();
            using RemoteConfigService service = new RemoteConfigService(
                new InMemorySaveService(),
                Values(("lives", RemoteConfigValue.FromInteger(3))), "test",
                new StaticSource(Values(("lives", RemoteConfigValue.FromInteger(5)))),
                applier);
            List<long> notifications = new List<long>();
            service.Changed += snapshot =>
            {
                Assert.That(applier.Applied, Is.SameAs(snapshot));
                notifications.Add(snapshot.GetInteger("lives"));
            };

            for (int index = 0; index < failures; index++)
            {
                await ExpectApplicationFailureAsync(async () => await service.RefreshAsync());
                Assert.That(service.Current.GetInteger("lives"), Is.EqualTo(5));
                Assert.That(service.LastError, Does.Contain("runtime outputs"));
                Assert.That(notifications, Is.Empty);
            }

            applier.ShouldFail = false;
            await service.RefreshAsync();
            Assert.That(service.LastError, Is.Null.Or.Empty);
            await service.RefreshAsync();
            Assert.That(notifications, Is.EqualTo(new long[] { 5 }));
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task Override_WhenApplicationRecovers_NotifiesSetAndClearOnce(bool clear)
        {
            ControlledApplier applier = new ControlledApplier { ShouldFail = false };
            using RemoteConfigService service = new RemoteConfigService(
                new InMemorySaveService(),
                Values(("lives", RemoteConfigValue.FromInteger(3))), "test",
                snapshotApplier: applier);
            if (clear)
            {
                await service.SetOverrideAsync("lives", RemoteConfigValue.FromInteger(10));
            }
            List<long> notifications = new List<long>();
            service.Changed += snapshot =>
            {
                Assert.That(applier.Applied, Is.SameAs(snapshot));
                notifications.Add(snapshot.GetInteger("lives"));
            };
            Func<Task> change = clear
                ? () => service.ClearOverrideAsync("lives")
                : () => service.SetOverrideAsync("lives", RemoteConfigValue.FromInteger(10));
            applier.ShouldFail = true;
            await ExpectApplicationFailureAsync(change);
            await ExpectApplicationFailureAsync(change);
            Assert.That(service.LastError, Does.Contain("runtime outputs"));
            Assert.That(notifications, Is.Empty);
            applier.ShouldFail = false;
            await change();
            Assert.That(service.LastError, Is.Null.Or.Empty);
            await change();
            Assert.That(service.LastError, Is.Null.Or.Empty);
            Assert.That(notifications, Is.EqualTo(new long[] { clear ? 3 : 10 }));
            Assert.That(service.BaseSnapshot.GetInteger("lives"), Is.EqualTo(3));
        }

        [Test]
        public async Task Override_WhenFailedChangeReturnsToNotifiedValues_DoesNotNotify()
        {
            ControlledApplier applier = new ControlledApplier { ShouldFail = false };
            using RemoteConfigService service = new RemoteConfigService(
                new InMemorySaveService(),
                Values(("lives", RemoteConfigValue.FromInteger(3))), "test",
                snapshotApplier: applier);
            await service.SetOverrideAsync("lives", RemoteConfigValue.FromInteger(7));
            int notifications = 0;
            service.Changed += _ => notifications++;
            applier.ShouldFail = true;
            await ExpectApplicationFailureAsync(() =>
                service.SetOverrideAsync("lives", RemoteConfigValue.FromInteger(10)));
            applier.ShouldFail = false;
            await service.SetOverrideAsync("lives", RemoteConfigValue.FromInteger(7));
            Assert.That(applier.Applied.GetInteger("lives"), Is.EqualTo(7));
            Assert.That(notifications, Is.Zero);
        }

        [Test]
        public async Task Refresh_WhenAlreadyCanceled_DoesNotAccessDependencies()
        {
            GatedSource provider = new GatedSource();
            BoundarySaveService save = new BoundarySaveService();
            RecordingApplier applier = new RecordingApplier();
            using RemoteConfigService service = CreateBoundaryService(save, provider, applier);
            using CancellationTokenSource cancellation = new CancellationTokenSource();
            cancellation.Cancel();
            await ExpectCancellationAsync(() => service.RefreshAsync(cancellation.Token));
            Assert.That(provider.FetchCount, Is.Zero);
            Assert.That(save.LoadCount, Is.Zero);
            Assert.That(save.SaveCount, Is.Zero);
            Assert.That(applier.ApplyCount, Is.Zero);
            Assert.That(service.Current.GetInteger("lives"), Is.EqualTo(3));
        }

        [Test]
        public async Task Refresh_WhenWaitingCallerCancels_PreservesActiveOwnerAndAllowsRetry()
        {
            GatedSource provider = new GatedSource();
            BoundarySaveService save = new BoundarySaveService();
            RecordingApplier applier = new RecordingApplier();
            using RemoteConfigService service = CreateBoundaryService(save, provider, applier);
            using CancellationTokenSource cancellation = new CancellationTokenSource();
            Task active = service.RefreshAsync();
            try
            {
                Assert.That(provider.FetchCount, Is.EqualTo(1));
                Task waiting = service.RefreshAsync(cancellation.Token);
                cancellation.Cancel();
                await ExpectCancellationAsync(() => waiting);
                Assert.That(active.IsCompleted, Is.False);
                Assert.That(provider.FetchCount, Is.EqualTo(1));
                Assert.That(save.SaveCount, Is.Zero);
                Assert.That(applier.ApplyCount, Is.Zero);
            }
            finally
            {
                provider.Complete();
                await active;
            }
            await service.RefreshAsync();
            Assert.That(provider.FetchCount, Is.EqualTo(2));
            Assert.That(save.SaveCount, Is.EqualTo(2));
            Assert.That(applier.ApplyCount, Is.EqualTo(2));
        }

        [Test]
        public async Task Refresh_WhenFetchIsCanceled_UsesLoadedCache()
        {
            BoundarySaveService save = new BoundarySaveService();
            using (RemoteConfigService writer = CreateBoundaryService(save, ReadySource(), new RecordingApplier()))
            {
                await writer.RefreshAsync();
            }

            RecordingApplier applier = new RecordingApplier();
            using RemoteConfigService service = CreateBoundaryService(save, new NeverCompletingSource(), applier);
            using CancellationTokenSource cancellation = new CancellationTokenSource();
            int notifications = 0;
            service.Changed += _ => notifications++;
            Task refresh = service.RefreshAsync(cancellation.Token);
            cancellation.Cancel();
            await ExpectCancellationAsync(() => refresh);
            Assert.That(service.Current.Origin, Is.EqualTo(RemoteConfigOrigin.Cache));
            Assert.That(service.Current.GetInteger("lives"), Is.EqualTo(5));
            Assert.That(service.LastError, Is.Not.Null);
            Assert.That(applier.ApplyCount, Is.EqualTo(1));
            Assert.That(notifications, Is.EqualTo(1));
        }

        [Test]
        public async Task Refresh_WhenProviderReturnsAfterCancellation_DoesNotCommit()
        {
            GatedSource provider = new GatedSource();
            BoundarySaveService save = new BoundarySaveService();
            RecordingApplier applier = new RecordingApplier();
            using RemoteConfigService service = CreateBoundaryService(save, provider, applier);
            using CancellationTokenSource cancellation = new CancellationTokenSource();
            int notifications = 0;
            service.Changed += _ => notifications++;
            Task refresh = service.RefreshAsync(cancellation.Token);
            cancellation.Cancel();
            provider.Complete();
            await ExpectCancellationAsync(() => refresh);
            Assert.That(service.Current.GetInteger("lives"), Is.EqualTo(3));
            Assert.That(save.SaveCount, Is.Zero);
            Assert.That(applier.ApplyCount, Is.Zero);
            Assert.That(notifications, Is.Zero);
        }

        [Test]
        public async Task Refresh_WhenCallerCancelsAfterCachePersistence_CompletesCommitAndOutputs()
        {
            using CancellationTokenSource cancellation = new CancellationTokenSource();
            BoundarySaveService save = new BoundarySaveService { AfterSave = cancellation.Cancel };
            ControlledApplier applier = new ControlledApplier { ShouldFail = false };
            using RemoteConfigService service = CreateBoundaryService(save, ReadySource(), applier);
            int notifications = 0;
            service.Changed += snapshot =>
            {
                Assert.That(applier.Applied, Is.SameAs(snapshot));
                notifications++;
            };
            RemoteConfigSnapshot result = await service.RefreshAsync(cancellation.Token);
            Assert.That(cancellation.IsCancellationRequested, Is.True);
            Assert.That(result.GetInteger("lives"), Is.EqualTo(5));
            Assert.That(service.Current, Is.SameAs(result));
            Assert.That(notifications, Is.EqualTo(1));
            using RemoteConfigService reader = CreateBoundaryService(save, null, null);
            Assert.That((await reader.RefreshAsync()).GetInteger("lives"), Is.EqualTo(5));
        }

        [Test]
        public async Task Refresh_WhenFailedCacheWriteAlsoCancels_DoesNotCommit()
        {
            using CancellationTokenSource cancellation = new CancellationTokenSource();
            BoundarySaveService save = new BoundarySaveService
            {
                BeforeSave = () =>
                {
                    cancellation.Cancel();
                    throw new ApplicationException("Controlled cache failure.");
                }
            };
            RecordingApplier applier = new RecordingApplier();
            using RemoteConfigService service = CreateBoundaryService(save, ReadySource(), applier);
            int notifications = 0;
            service.Changed += _ => notifications++;
            await ExpectCancellationAsync(() => service.RefreshAsync(cancellation.Token));
            Assert.That(service.Current.GetInteger("lives"), Is.EqualTo(3));
            Assert.That(applier.ApplyCount, Is.Zero);
            Assert.That(notifications, Is.Zero);
            using RemoteConfigService reader = CreateBoundaryService(save, null, null);
            Assert.That((await reader.RefreshAsync()).GetInteger("lives"), Is.EqualTo(3));
        }

        [Test]
        public async Task Refresh_WhenCacheWriteFails_UsesRemoteValuesAndClearsErrorOnRecovery()
        {
            BoundarySaveService save = new BoundarySaveService
            {
                BeforeSave = () => throw new ApplicationException("Controlled cache failure.")
            };
            RecordingApplier applier = new RecordingApplier();
            using RemoteConfigService service = CreateBoundaryService(save, ReadySource(), applier);
            int notifications = 0;
            service.Changed += _ => notifications++;
            Assert.That((await service.RefreshAsync()).GetInteger("lives"), Is.EqualTo(5));
            Assert.That(service.LastError, Does.Contain("cache could not be updated"));
            Assert.That(applier.ApplyCount, Is.EqualTo(1));
            using (RemoteConfigService reader = CreateBoundaryService(save, null, null))
            {
                Assert.That((await reader.RefreshAsync()).GetInteger("lives"), Is.EqualTo(3));
            }
            save.BeforeSave = null;
            await service.RefreshAsync();
            Assert.That(service.LastError, Is.Null.Or.Empty);
            Assert.That(applier.ApplyCount, Is.EqualTo(2));
            Assert.That(notifications, Is.EqualTo(1));
            using RemoteConfigService recovered = CreateBoundaryService(save, null, null);
            Assert.That((await recovered.RefreshAsync()).GetInteger("lives"), Is.EqualTo(5));
        }

        [TestCase("refresh")]
        [TestCase("set")]
        [TestCase("clear")]
        public async Task Dispose_WhenRepeated_RejectsLaterMutations(string operation)
        {
            BoundarySaveService save = new BoundarySaveService();
            GatedSource provider = new GatedSource();
            RecordingApplier applier = new RecordingApplier();
            using RemoteConfigService service = CreateBoundaryService(save, provider, applier);
            service.Dispose();
            service.Dispose();
            try
            {
                switch (operation)
                {
                    case "refresh":
                        await service.RefreshAsync();
                        break;
                    case "set":
                        await service.SetOverrideAsync("lives", RemoteConfigValue.FromInteger(10));
                        break;
                    default:
                        await service.ClearOverrideAsync("lives");
                        break;
                }
                Assert.Fail("Disposed service must reject mutations.");
            }
            catch (ObjectDisposedException)
            {
            }
            Assert.That(provider.FetchCount, Is.Zero);
            Assert.That(save.LoadCount, Is.Zero);
            Assert.That(save.SaveCount, Is.Zero);
            Assert.That(applier.ApplyCount, Is.Zero);
            Assert.That(service.Current.GetInteger("lives"), Is.EqualTo(3));
            Assert.That(service.IsOverridden("lives"), Is.False);
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task Override_WhenRefreshOutputRecovers_ClearsApplicationError(bool clear)
        {
            ControlledApplier applier = new ControlledApplier { ShouldFail = false };
            using RemoteConfigService service = CreateBoundaryService(
                new InMemorySaveService(), ReadySource(), applier);
            if (clear)
            {
                await service.SetOverrideAsync("lives", RemoteConfigValue.FromInteger(10));
            }
            applier.ShouldFail = true;
            await ExpectApplicationFailureAsync(async () => await service.RefreshAsync());
            Assert.That(service.LastError, Does.Contain("runtime outputs"));
            applier.ShouldFail = false;
            int notifications = 0;
            service.Changed += snapshot =>
            {
                Assert.That(service.LastError, Is.Null.Or.Empty);
                Assert.That(applier.Applied, Is.SameAs(snapshot));
                notifications++;
            };
            if (clear)
            {
                await service.ClearOverrideAsync("lives");
            }
            else
            {
                await service.SetOverrideAsync("lives", RemoteConfigValue.FromInteger(10));
            }
            Assert.That(service.LastError, Is.Null.Or.Empty);
            Assert.That(notifications, Is.EqualTo(1));
            Assert.That(service.BaseSnapshot.GetInteger("lives"), Is.EqualTo(5));
            Assert.That(service.Current.GetInteger("lives"), Is.EqualTo(clear ? 5 : 10));
        }

        [TestCase(false, false)]
        [TestCase(false, true)]
        [TestCase(true, false)]
        [TestCase(true, true)]
        public async Task Override_WhenOutputsRecover_PreservesUnresolvedSourceError(bool providerFails, bool clear)
        {
            BoundarySaveService save = new BoundarySaveService();
            RecoverableSource source = new RecoverableSource { ShouldFail = providerFails };
            if (!providerFails)
            {
                save.BeforeSave = () => throw new ApplicationException("Controlled cache failure.");
            }
            ControlledApplier applier = new ControlledApplier { ShouldFail = false };
            using RemoteConfigService service = CreateBoundaryService(save, source, applier);
            if (clear)
            {
                await service.SetOverrideAsync("lives", RemoteConfigValue.FromInteger(10));
            }
            if (providerFails)
            {
                try
                {
                    await service.RefreshAsync();
                    Assert.Fail("Provider fetch must fail.");
                }
                catch (InvalidOperationException exception)
                {
                    Assert.That(exception.InnerException, Is.TypeOf<ApplicationException>());
                }
            }
            else
            {
                await service.RefreshAsync();
            }
            string sourceError = service.LastError;
            Assert.That(sourceError, Does.Contain(providerFails
                ? "Controlled provider failure" : "cache could not be updated"));
            Func<Task> change = clear
                ? () => service.ClearOverrideAsync("lives")
                : () => service.SetOverrideAsync("lives", RemoteConfigValue.FromInteger(10));
            applier.ShouldFail = true;
            await ExpectApplicationFailureAsync(change);
            Assert.That(service.LastError, Does.Contain("runtime outputs"));
            applier.ShouldFail = false;
            await change();
            Assert.That(service.LastError, Is.EqualTo(sourceError));
            await change();
            Assert.That(service.LastError, Is.EqualTo(sourceError));
            source.ShouldFail = false;
            save.BeforeSave = null;
            await service.RefreshAsync();
            Assert.That(service.LastError, Is.Null.Or.Empty);
        }

        private sealed class RecoverableSource : IRemoteConfigSource
        {
            public bool ShouldFail { get; set; }

            public Task<RemoteConfigPayload> FetchAsync(CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (ShouldFail)
                {
                    throw new ApplicationException("Controlled provider failure.");
                }
                return ReadySource().FetchAsync(cancellationToken);
            }
        }

        private static RemoteConfigService CreateBoundaryService(
            ISaveService save, IRemoteConfigSource source, IRemoteConfigSnapshotApplier applier)
        {
            return new RemoteConfigService(save,
                Values(("lives", RemoteConfigValue.FromInteger(3))), "test", source, applier);
        }

        private static StaticSource ReadySource()
        {
            return new StaticSource(Values(("lives", RemoteConfigValue.FromInteger(5))));
        }

        private static async Task ExpectCancellationAsync(Func<Task> operation)
        {
            try
            {
                Task task = operation();
                using CancellationTokenSource deadline = new CancellationTokenSource();
                Task timeout = Task.Delay(TimeSpan.FromSeconds(5), deadline.Token);
                Task completed = await Task.WhenAny(task, timeout);
                deadline.Cancel();
                Assert.That(completed, Is.SameAs(task), "Cancellation did not settle within the deadline.");
                await task;
                Assert.Fail("Operation must be canceled.");
            }
            catch (OperationCanceledException)
            {
            }
        }

        private sealed class GatedSource : IRemoteConfigSource
        {
            private readonly TaskCompletionSource<RemoteConfigPayload> _completion =
                new TaskCompletionSource<RemoteConfigPayload>(TaskCreationOptions.RunContinuationsAsynchronously);

            public int FetchCount { get; private set; }

            public Task<RemoteConfigPayload> FetchAsync(CancellationToken cancellationToken = default)
            {
                FetchCount++;
                return _completion.Task;
            }

            public void Complete()
            {
                _completion.TrySetResult(new RemoteConfigPayload(
                    Values(("lives", RemoteConfigValue.FromInteger(5))), DateTimeOffset.UtcNow));
            }
        }

        private sealed class BoundarySaveService : ISaveService
        {
            private readonly InMemorySaveService _inner = new InMemorySaveService();

            public Action BeforeSave { get; set; }
            public Action AfterSave { get; set; }
            public int LoadCount { get; private set; }
            public int SaveCount { get; private set; }

            public async Task SaveAsync<TValue>(string key, TValue value,
                CancellationToken cancellationToken = default)
            {
                SaveCount++;
                BeforeSave?.Invoke();
                await _inner.SaveAsync(key, value, cancellationToken);
                AfterSave?.Invoke();
            }

            public Task<SaveLoadResult<TValue>> TryLoadAsync<TValue>(string key,
                CancellationToken cancellationToken = default)
            {
                LoadCount++;
                return _inner.TryLoadAsync<TValue>(key, cancellationToken);
            }

            public Task<TValue> LoadAsync<TValue>(string key, CancellationToken cancellationToken = default)
            {
                return _inner.LoadAsync<TValue>(key, cancellationToken);
            }

            public Task<bool> ExistsAsync(string key, CancellationToken cancellationToken = default)
            {
                return _inner.ExistsAsync(key, cancellationToken);
            }

            public Task DeleteAsync(string key, CancellationToken cancellationToken = default)
            {
                return _inner.DeleteAsync(key, cancellationToken);
            }

            public Task DeleteAllAsync(CancellationToken cancellationToken = default)
            {
                return _inner.DeleteAllAsync(cancellationToken);
            }
        }

        private static async Task ExpectApplicationFailureAsync(Func<Task> operation)
        {
            try
            {
                await operation();
                Assert.Fail("Output application must fail.");
            }
            catch (InvalidOperationException exception)
            {
                Assert.That(exception.InnerException, Is.TypeOf<ApplicationException>());
            }
        }

        private sealed class ControlledApplier : IRemoteConfigSnapshotApplier
        {
            public bool ShouldFail { get; set; } = true;
            public RemoteConfigSnapshot Applied { get; private set; }

            public Task ApplyAsync(RemoteConfigSnapshot snapshot,
                CancellationToken cancellationToken = default)
            {
                if (ShouldFail)
                {
                    throw new ApplicationException("Controlled output failure.");
                }
                Applied = snapshot;
                return Task.CompletedTask;
            }
        }

        private static IReadOnlyDictionary<string, RemoteConfigValue> Values(
            params (string Key, RemoteConfigValue Value)[] values)
        {
            var result = new Dictionary<string, RemoteConfigValue>(StringComparer.Ordinal);
            for (int index = 0; index < values.Length; index++)
            {
                result.Add(values[index].Key, values[index].Value);
            }

            return result;
        }
    }

    internal sealed class StaticSource : IRemoteConfigSource
    {
        private readonly IReadOnlyDictionary<string, RemoteConfigValue> _values;

        public StaticSource(IReadOnlyDictionary<string, RemoteConfigValue> values)
        {
            _values = values;
        }

        public Task<RemoteConfigPayload> FetchAsync(CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(new RemoteConfigPayload(_values, DateTimeOffset.UtcNow));
        }
    }

    internal sealed class NeverCompletingSource : IRemoteConfigSource
    {
        public Task<RemoteConfigPayload> FetchAsync(CancellationToken cancellationToken = default)
        {
            return Task.Delay(Timeout.Infinite, cancellationToken)
                .ContinueWith<RemoteConfigPayload>(
                    _ => null,
                    CancellationToken.None,
                    TaskContinuationOptions.ExecuteSynchronously,
                    TaskScheduler.Default);
        }
    }

    internal sealed class RecordingApplier : IRemoteConfigSnapshotApplier
    {
        public int ApplyCount { get; private set; }

        public Task ApplyAsync(RemoteConfigSnapshot snapshot, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            ApplyCount++;
            return Task.CompletedTask;
        }
    }

    internal sealed class InMemorySaveService : ISaveService
    {
        private readonly Dictionary<string, object> _values =
            new Dictionary<string, object>(StringComparer.Ordinal);

        public Task SaveAsync<TValue>(string key, TValue value, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            _values[key] = value;
            return Task.CompletedTask;
        }

        public Task<TValue> LoadAsync<TValue>(string key, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!_values.TryGetValue(key, out object value))
            {
                throw new InvalidOperationException("Save value not found.");
            }

            return Task.FromResult((TValue)value);
        }

        public Task<SaveLoadResult<TValue>> TryLoadAsync<TValue>(
            string key,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(
                _values.TryGetValue(key, out object value)
                    ? SaveLoadResult<TValue>.Succeeded((TValue)value)
                    : SaveLoadResult<TValue>.NotFound());
        }

        public Task<bool> ExistsAsync(string key, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(_values.ContainsKey(key));
        }

        public Task DeleteAsync(string key, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            _values.Remove(key);
            return Task.CompletedTask;
        }

        public Task DeleteAllAsync(CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            _values.Clear();
            return Task.CompletedTask;
        }
    }
}
