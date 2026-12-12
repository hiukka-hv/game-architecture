using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Game.Persistent;
using NUnit.Framework;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.PlayerProgress;
using UnityArchitect.Systems.PlayerProgress;
using UnityArchitect.Systems.Save;
using UnityEngine;

namespace Game.PlayerProgress.Tests
{
    public sealed class GamePlayerProgressCapacityTests
    {
        [Test]
        public async Task Cloud_WhenLargeGameAndSettingsSaved_RestoresEverySectionThroughApprovedReload()
        {
            ApplicationBuilder builder = new ApplicationBuilder();
            MemoryStorage storage = new MemoryStorage();
            Serializer serializer = new Serializer();
            builder.Services.AddSingleton<ISaveStorage>(storage);
            builder.Services.AddSingleton<ISaveSerializer>(serializer);
            builder.Modules.Add(new SaveModule());
            using (IApplication application = builder.Build())
            {
                IVersionedSaveService save = application.Services.GetRequiredService<IVersionedSaveService>();
                GamePlayerProgressCatalog catalog = new GamePlayerProgressCatalog(serializer, 1024 * 1024);
                PlayerProgressDataDefinition<SampleData> data = new PlayerProgressDataDefinition<SampleData>(
                    "game.data", 3, () => new SampleData(), value => null);
                catalog.Register(data);
                catalog.Register(GameSettingsProgressDefinition.Definition);
                PlayerProgressProfile guest = new PlayerProgressProfile("environment", "local", "guest",
                    PlayerProgressProfileKind.Guest);
                PlayerProgressProfile player = new PlayerProgressProfile("environment", "ugs/project", "A",
                    PlayerProgressProfileKind.Player);
                GamePlayerProgressService progress = new GamePlayerProgressService(catalog, save);
                await progress.OpenAsync(guest, true);
                PlayerProgressDraft draft = progress.Session.BeginEdit();
                string payload = new string('x', 900 * 1024);
                draft.Set(data, new SampleData { Value = 73, Payload = payload });
                draft.Set(GameSettingsProgressDefinition.Definition, new GameSettingsProgressDefinition
                {
                    HasValue = true,
                    Value = new Game.Settings.GameSettingsData
                    {
                        LanguageCode = "vi", QualityPresetId = "high", MasterVolume = 0.75f,
                        MusicVolume = 0.5f, SoundVolume = 0.25f, VibrationEnabled = true
                    }
                });
                Assert.That((await progress.CommitAsync(progress.Session, draft, true)).Success, Is.True);
                PlayerProgressSnapshot expected = progress.Session.DurableCheckpoint.Snapshot;
                GamePlayerCloudProgressTests.Authentication authentication =
                    new GamePlayerCloudProgressTests.Authentication();
                GamePlayerCloudProgressTests.Remote remote = new GamePlayerCloudProgressTests.Remote(player)
                {
                    WireCapacity = new UnityCloudSaveCapacityOptions(),
                    Result = new PlayerProgressCloudReadResult(player, PlayerProgressCloudReadStatus.ObservedEmpty,
                        Array.Empty<PlayerProgressCloudCandidate>())
                };
                GamePlayerCloudProgressTests.Routes routes = new GamePlayerCloudProgressTests.Routes();
                GamePlayerCloudProgressService cloud = new GamePlayerCloudProgressService(authentication, remote,
                    remote, progress, new GamePlayerProgressLoadFlow(progress), save);
                try
                {
                    await cloud.CheckAsync();
                    await cloud.ConfirmInitialSaveAsync(routes);
                    Assert.That(remote.Writes, Is.EqualTo(1));
                    Assert.That(cloud.Capture().Status, Is.EqualTo(GamePlayerCloudProgressSnapshot.State.Ready));
                    Assert.That(remote.LastUpload.EnvelopeSize, Is.GreaterThan(128 * 1024));
                    PlayerProgressSnapshot saved = remote.Result.Candidates[0].Snapshot;
                    Assert.That(saved.Sections.Count, Is.EqualTo(expected.Sections.Count));
                    for (int index = 0; index < expected.Sections.Count; index++)
                    {
                        Assert.That(saved.Sections[index].Id, Is.EqualTo(expected.Sections[index].Id));
                        Assert.That(saved.Sections[index].SchemaVersion,
                            Is.EqualTo(expected.Sections[index].SchemaVersion));
                        Assert.That(saved.Sections[index].CopyPayload(),
                            Is.EqualTo(expected.Sections[index].CopyPayload()));
                    }
                    await cloud.CloseAsync();
                    await progress.ShutdownAsync();
                    await storage.DeleteAllAsync();
                    progress = new GamePlayerProgressService(catalog, save);
                    await progress.OpenAsync(guest, true);
                    cloud = new GamePlayerCloudProgressService(authentication, remote, remote,
                        progress, new GamePlayerProgressLoadFlow(progress), save);
                    await cloud.CheckAsync();
                    Assert.That(cloud.Capture().Status, Is.EqualTo(GamePlayerCloudProgressSnapshot.State.AwaitingLoad));
                    await cloud.ConfirmLoadAsync(routes);
                    Assert.That(progress.Session.Read(data).Payload, Is.EqualTo(payload));
                    Assert.That(progress.Session.Read(data).Value, Is.EqualTo(73));
                    Game.Settings.GameSettingsData settings =
                        progress.Session.Read(GameSettingsProgressDefinition.Definition).Value;
                    Assert.That(settings.LanguageCode, Is.EqualTo("vi"));
                    Assert.That(settings.MasterVolume, Is.EqualTo(0.75f));
                    Assert.That(settings.VibrationEnabled, Is.True);
                    AssertSnapshot(saved, progress.Session.DurableCheckpoint.Snapshot);
                    Assert.That(remote.Writes, Is.EqualTo(1));
                    Assert.That(routes.Restarts, Is.EqualTo(2));
                }
                finally
                {
                    await cloud.CloseAsync();
                    await progress.ShutdownAsync();
                }
            }
        }

        [TestCase(129 * 1024)]
        [TestCase(1024 * 1024)]
        public async Task Checkpoint_WhenLarge_RoundTripsEverySectionAndPendingUpload(int size)
        {
            ApplicationBuilder builder = new ApplicationBuilder();
            builder.Services.AddSingleton<ISaveStorage>(new MemoryStorage());
            builder.Services.AddSingleton<ISaveSerializer>(new Serializer());
            builder.Modules.Add(new SaveModule());
            using (IApplication application = builder.Build())
            {
                IVersionedSaveService save = application.Services.GetRequiredService<IVersionedSaveService>();
                PlayerProgressProfile profile = new PlayerProgressProfile("environment", "ugs/project", "player",
                    PlayerProgressProfileKind.Player);
                UnityCloudSaveCapacityOptions options = new UnityCloudSaveCapacityOptions();
                PlayerProgressLocalSession local = new PlayerProgressLocalSession(save, profile,
                    options.Capacity.MaximumPayloadBytes, PlayerProgressStorageConfig.DefaultMaximumEnvelopeBytes);
                await local.OpenAsync();
                PlayerProgressSnapshot expected = new PlayerProgressSnapshot(Guid.NewGuid().ToString("N"), new[]
                {
                    new PlayerProgressSection("settings", 2, Encoding.UTF8.GetBytes("{\"language\":\"vi\"}")),
                    new PlayerProgressSection("inventory", 7, new byte[size - 17])
                });
                PlayerProgressCheckpoint checkpoint = await local.CheckpointAsync(expected);
                string candidateId = Guid.NewGuid().ToString("N");
                string operationId = Guid.NewGuid().ToString("N");
                UnityCloudSaveEnvelopeCodec codec = new UnityCloudSaveEnvelopeCodec(options);
                UnityCloudSaveEnvelopeCodec.Envelope encoded = codec.Encode(profile, checkpoint.Snapshot,
                    candidateId, operationId, Array.Empty<PlayerProgressCloudReference>(),
                    Array.Empty<PlayerProgressCloudReference>()).Value;
                Assert.That(encoded, Is.Not.Null);
                new UnityCloudSaveCandidateWriter(null, options).EncodeRequest(encoded.CopyBytes(), candidateId, null);
                PlayerProgressPendingUpload upload = await local.PrepareUploadAsync(checkpoint, candidateId,
                    operationId, encoded.CopyBytes());
                await local.BeginUploadSubmissionAsync(upload);
                await local.CloseAsync();
                local = new PlayerProgressLocalSession(save, profile, options.Capacity.MaximumPayloadBytes,
                    PlayerProgressStorageConfig.DefaultMaximumEnvelopeBytes);
                Assert.That(await local.OpenAsync(), Is.EqualTo(VersionedSaveLoadStatus.Succeeded));
                Assert.That(local.Current.PendingUpload.CopyEnvelope(), Is.EqualTo(encoded.CopyBytes()));
                Assert.That(local.Current.PendingUpload.ContentHash, Is.EqualTo(encoded.ContentHash));
                UnityCloudSaveEnvelopeCodec.Result restored = codec.Decode(profile,
                    UnityCloudSaveCandidateReader.CandidatePrefix + candidateId,
                    Encoding.UTF8.GetString(local.Current.PendingUpload.CopyEnvelope()));
                Assert.That(restored.State, Is.EqualTo(UnityCloudSaveEnvelopeCodec.Status.Succeeded));
                AssertSnapshot(expected, restored.Value.Snapshot);
                AssertSnapshot(expected, local.Current.Snapshot);
                await local.CloseAsync();
            }
        }

        [Test]
        public async Task Session_WhenCustomProviderUsesLargerEnvelope_DoesNotInheritUnityLegacyCeiling()
        {
            ApplicationBuilder builder = new ApplicationBuilder();
            builder.Services.AddSingleton<ISaveStorage>(new MemoryStorage());
            Serializer serializer = new Serializer();
            builder.Services.AddSingleton<ISaveSerializer>(serializer);
            builder.Modules.Add(new SaveModule());
            using (IApplication application = builder.Build())
            {
                IVersionedSaveService save = application.Services.GetRequiredService<IVersionedSaveService>();
                GamePlayerProgressCatalog catalog = new GamePlayerProgressCatalog(serializer, 1024, 4 * 1024 * 1024);
                catalog.Register(new PlayerProgressDataDefinition<SampleData>("game.data", 1,
                    () => new SampleData(), data => null));
                PlayerProgressProfile profile = new PlayerProgressProfile("test", "custom", "player",
                    PlayerProgressProfileKind.Player);
                PlayerProgressSession session = new PlayerProgressSession(catalog.Registry, save, profile,
                    catalog.MaximumEnvelopeBytes);
                Assert.That((await session.OpenAsync(true)).Success, Is.True);
                CustomProvider provider = new CustomProvider();
                provider.Capacity.ValidateSnapshot(session.DurableCheckpoint.Snapshot);
                byte[] bytes = Encoding.UTF8.GetBytes(new string('x', 3 * 1024 * 1024 + 1));
                provider.Capacity.ValidateEnvelope(bytes);
                PlayerProgressPendingUpload pending = await session.PrepareUploadAsync(session.DurableCheckpoint,
                    Guid.NewGuid().ToString("N"), Guid.NewGuid().ToString("N"), bytes);
                await session.BeginUploadSubmissionAsync(pending);
                await session.CloseAsync();
                session = new PlayerProgressSession(catalog.Registry, save, profile, catalog.MaximumEnvelopeBytes);
                Assert.That((await session.OpenAsync()).Success, Is.True);
                Assert.That(session.DurableCheckpoint.PendingUpload.CopyEnvelope(), Is.EqualTo(bytes));
                await session.CloseAsync();
            }
        }

        [Test]
        public void Capture_WhenInspectorChangesAfterCapture_LeavesActiveProviderBudgetsUnchanged()
        {
            UnityPlayerProgressCapacityConfig config = new UnityPlayerProgressCapacityConfig();
            UnityCloudSaveCapacityOptions captured = config.Capture();
            JsonUtility.FromJsonOverwrite("{\"maximumPayloadBytes\":2048}", config);
            Assert.That(captured.Capacity.MaximumPayloadBytes, Is.EqualTo(1024 * 1024));
            Assert.That(config.Capture().Capacity.MaximumPayloadBytes, Is.EqualTo(2048));
            JsonUtility.FromJsonOverwrite("{\"maximumRequestBytes\":1}", config);
            Assert.Throws<ArgumentException>(() => config.Capture());
        }

        [TestCase(0)]
        [TestCase(-1)]
        public void Storage_WhenCapacityInvalid_RejectsBeforeSessionCreation(int size)
        {
            PlayerProgressStorageConfig config = new PlayerProgressStorageConfig();
            JsonUtility.FromJsonOverwrite("{\"maximumEnvelopeBytes\":" + size + "}", config);
            Assert.Throws<InvalidOperationException>(() => config.Validate());
        }

        private static void AssertSnapshot(PlayerProgressSnapshot expected, PlayerProgressSnapshot actual)
        {
            Assert.That(actual.Id, Is.EqualTo(expected.Id));
            Assert.That(actual.Sections.Count, Is.EqualTo(expected.Sections.Count));
            for (int index = 0; index < expected.Sections.Count; index++)
            {
                Assert.That(actual.Sections[index].Id, Is.EqualTo(expected.Sections[index].Id));
                Assert.That(actual.Sections[index].SchemaVersion, Is.EqualTo(expected.Sections[index].SchemaVersion));
                Assert.That(actual.Sections[index].CopyPayload(), Is.EqualTo(expected.Sections[index].CopyPayload()));
            }
        }

        private sealed class CustomProvider : IPlayerProgressCloudCapacitySource
        {
            public PlayerProgressCloudCapacity Capacity { get; } =
                new PlayerProgressCloudCapacity(1024, 4 * 1024 * 1024);
        }

        [Serializable]
        private sealed class SampleData
        {
            public int Value = 1;
            public string Payload = string.Empty;
        }

        private sealed class Serializer : ISaveSerializer
        {
            public byte[] Serialize<T>(T value) => Encoding.UTF8.GetBytes(JsonUtility.ToJson(value));
            public T Deserialize<T>(byte[] bytes) => JsonUtility.FromJson<T>(Encoding.UTF8.GetString(bytes));
        }

        private sealed class MemoryStorage : ISaveStorage
        {
            private readonly Dictionary<string, byte[]> _values = new Dictionary<string, byte[]>();
            public Task WriteAsync(string key, byte[] data, CancellationToken cancellationToken = default)
            {
                _values[key] = (byte[])data.Clone();
                return Task.CompletedTask;
            }
            public Task<byte[]> ReadAsync(string key, CancellationToken cancellationToken = default)
                => TryReadAsync(key, cancellationToken);
            public Task<byte[]> TryReadAsync(string key, CancellationToken cancellationToken = default)
                => Task.FromResult(_values.TryGetValue(key, out byte[] bytes) ? (byte[])bytes.Clone() : null);
            public Task<bool> ExistsAsync(string key, CancellationToken cancellationToken = default)
                => Task.FromResult(_values.ContainsKey(key));
            public Task DeleteAsync(string key, CancellationToken cancellationToken = default)
            {
                _values.Remove(key);
                return Task.CompletedTask;
            }
            public Task DeleteAllAsync(CancellationToken cancellationToken = default)
            {
                _values.Clear();
                return Task.CompletedTask;
            }
        }
    }
}
