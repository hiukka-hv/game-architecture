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
                Values(
                    ("enabled", RemoteConfigValue.FromBoolean(false)),
                    ("lives", RemoteConfigValue.FromInteger(3))),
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
                Values(
                    ("mode", RemoteConfigValue.FromBoolean(false)),
                    ("added", RemoteConfigValue.FromInteger(7))),
                "remote-config-test");

            RemoteConfigSnapshot snapshot = await reader.RefreshAsync();

            Assert.That(snapshot.Origin, Is.EqualTo(RemoteConfigOrigin.Cache));
            Assert.That(snapshot.GetBoolean("mode"), Is.False);
            Assert.That(snapshot.GetInteger("added"), Is.EqualTo(7));
            Assert.That(snapshot.TryGetValue("removed", out _), Is.False);
            StringAssert.Contains("ignored", reader.LastError);
        }

        [Test]
        public void ProviderTypeMismatchKeepsFallbackAndReportsFailure()
        {
            using var service = new RemoteConfigService(
                new InMemorySaveService(),
                Values(("enabled", RemoteConfigValue.FromBoolean(false))),
                "remote-config-test",
                new StaticSource(
                    Values(("enabled", RemoteConfigValue.FromString("yes")))));

            Assert.ThrowsAsync<InvalidOperationException>(
                async () => await service.RefreshAsync());

            Assert.That(
                service.Current.Origin,
                Is.EqualTo(RemoteConfigOrigin.Defaults));
            Assert.That(service.Current.GetBoolean("enabled"), Is.False);
            StringAssert.Contains("invalid key", service.LastError);
        }

        [Test]
        public async Task IdenticalValuesDoNotNotifyButReapplyOutputs()
        {
            var applier = new RecordingApplier();
            using var service = new RemoteConfigService(
                new InMemorySaveService(),
                Values(("enabled", RemoteConfigValue.FromBoolean(true))),
                "remote-config-test",
                new StaticSource(
                    Values(("enabled", RemoteConfigValue.FromBoolean(true)))),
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
            Assert.Throws<KeyNotFoundException>(
                () => snapshot.GetString("missing"));
            Assert.Throws<InvalidOperationException>(
                () => snapshot.GetBoolean("title"));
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
                new StaticSource(
                    Values(("enabled", RemoteConfigValue.FromBoolean(true)))),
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

            Assert.CatchAsync<OperationCanceledException>(
                async () => await refresh);
            Assert.That(
                service.Current.Origin,
                Is.EqualTo(RemoteConfigOrigin.Defaults));
        }

        private static IReadOnlyDictionary<string, RemoteConfigValue> Values(
            params (string Key, RemoteConfigValue Value)[] values)
        {
            var result = new Dictionary<string, RemoteConfigValue>(
                StringComparer.Ordinal);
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

        public StaticSource(
            IReadOnlyDictionary<string, RemoteConfigValue> values)
        {
            _values = values;
        }

        public Task<RemoteConfigPayload> FetchAsync(
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(
                new RemoteConfigPayload(_values, DateTimeOffset.UtcNow));
        }
    }

    internal sealed class NeverCompletingSource : IRemoteConfigSource
    {
        public Task<RemoteConfigPayload> FetchAsync(
            CancellationToken cancellationToken = default)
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

        public Task ApplyAsync(
            RemoteConfigSnapshot snapshot,
            CancellationToken cancellationToken = default)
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

        public Task SaveAsync<TValue>(
            string key,
            TValue value,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            _values[key] = value;
            return Task.CompletedTask;
        }

        public Task<TValue> LoadAsync<TValue>(
            string key,
            CancellationToken cancellationToken = default)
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

        public Task<bool> ExistsAsync(
            string key,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(_values.ContainsKey(key));
        }

        public Task DeleteAsync(
            string key,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            _values.Remove(key);
            return Task.CompletedTask;
        }

        public Task DeleteAllAsync(
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            _values.Clear();
            return Task.CompletedTask;
        }
    }
}
