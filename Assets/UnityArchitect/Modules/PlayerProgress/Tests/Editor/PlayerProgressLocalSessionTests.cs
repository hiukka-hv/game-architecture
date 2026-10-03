using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Systems.Save;

namespace UnityArchitect.Systems.PlayerProgress.Tests
{
    [Property("UnityArchitect.NUnitContract", "ContextFree")]
    public sealed class PlayerProgressLocalSessionTests
    {
        private IApplication _application;
        private MemoryStorage _storage;
        private IVersionedSaveService _save;

        [SetUp]
        public void SetUp()
        {
            _storage = new MemoryStorage();
            ApplicationBuilder builder = new ApplicationBuilder();
            builder.Services.AddSingleton<ISaveStorage>(_storage);
            builder.Services.AddSingleton<ISaveSerializer>(new JsonSerializer());
            builder.Modules.Add(new SaveModule());
            _application = builder.Build();
            _save = _application.Services.GetRequiredService<IVersionedSaveService>();
        }

        [TearDown]
        public void TearDown()
        {
            _application.Dispose();
        }

        [Test]
        public async Task CheckpointAsync_WhenProfilesDiffer_DoesNotOverwriteOtherProfiles()
        {
            PlayerProgressProfile[] profiles =
            {
                Profile("a"), Profile("b"), Profile("a", "other"),
                Profile("a", kind: PlayerProgressProfileKind.Guest),
                Profile("a", kind: PlayerProgressProfileKind.QaCopy),
                new PlayerProgressProfile("test", "other-authority", "a", PlayerProgressProfileKind.Player)
            };
            for (int index = 0; index < profiles.Length; index++)
            {
                PlayerProgressLocalSession session = Session(profiles[index]);
                Assert.That(await session.OpenAsync(), Is.EqualTo(VersionedSaveLoadStatus.NotFound));
                await session.CheckpointAsync(Snapshot((byte)index));
                await session.CloseAsync();
            }
            Assert.That(_storage.Values.Count, Is.EqualTo(profiles.Length));
            for (int index = 0; index < profiles.Length; index++)
            {
                PlayerProgressLocalSession session = Session(profiles[index]);
                Assert.That(await session.OpenAsync(), Is.EqualTo(VersionedSaveLoadStatus.Succeeded));
                Assert.That(session.Current.Snapshot.Sections[0].CopyPayload(), Is.EqualTo(new[] { (byte)index }));
                Assert.That(session.Current.IsPending, Is.True);
                await session.CloseAsync();
            }
        }

        [Test]
        public void Profile_WhenIdsContainSeparators_ProducesStableUnambiguousSafeKeys()
        {
            PlayerProgressProfile left = new PlayerProgressProfile("a|b", "c", "../user", 0);
            PlayerProgressProfile right = new PlayerProgressProfile("a", "b|c", "../user", 0);
            Assert.That(left.StorageKey, Is.Not.EqualTo(right.StorageKey));
            Assert.That(left.StorageKey, Is.EqualTo(new PlayerProgressProfile("a|b", "c", "../user", 0).StorageKey));
            Assert.DoesNotThrow(() => SaveKeyValidator.Validate(left.StorageKey));
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase(" padded")]
        [TestCase("padded ")]
        public void Profile_WhenIdentityIsInvalid_RejectsIt(string subject)
        {
            Assert.Throws<ArgumentException>(() => Profile(subject));
        }

        [Test]
        public async Task CloseAsync_WhenWriteIsInFlight_DrainsOldWriteAndRejectsQueuedWrite()
        {
            PlayerProgressLocalSession session = await OpenAsync();
            _storage.WriteGate = NewGate();
            Task first = session.CheckpointAsync(Snapshot(1));
            Task queued = session.CheckpointAsync(Snapshot(2));
            Task close = session.CloseAsync();
            Assert.That(close.IsCompleted, Is.False);
            _storage.WriteGate.SetResult(true);
            await first;
            await ExpectFailure<InvalidOperationException>(queued);
            await close;
            await session.CloseAsync();
            Assert.That(_storage.Writes, Is.EqualTo(1));
            await ExpectFailure<InvalidOperationException>(session.CheckpointAsync(Snapshot(3)));
        }

        [Test]
        public async Task OpenAsync_WhenCloseStartsDuringRead_DoesNotPublishOldPlayerData()
        {
            _storage.ReadGate = NewGate();
            PlayerProgressLocalSession session = Session();
            Task read = session.OpenAsync();
            Task close = session.CloseAsync();
            _storage.ReadGate.SetResult(true);
            await ExpectFailure<InvalidOperationException>(read);
            await close;
            Assert.That(session.Current, Is.Null);
        }

        [Test]
        public async Task CheckpointAsync_WhenCallerMutatesPayload_UsesCapturedSnapshot()
        {
            PlayerProgressLocalSession session = await OpenAsync();
            byte[] payload = { 2 };
            PlayerProgressSnapshot snapshot = new PlayerProgressSnapshot(Guid.NewGuid().ToString("N"),
                new[] { new PlayerProgressSection("wallet", 1, payload) });
            payload[0] = 9;
            await session.CheckpointAsync(snapshot);
            byte[] result = session.Current.Snapshot.Sections[0].CopyPayload();
            result[0] = 8;
            Assert.That(session.Current.Snapshot.Sections[0].CopyPayload(), Is.EqualTo(new byte[] { 2 }));
        }

        [Test]
        public async Task CheckpointAsync_WhenCanceledWhileQueued_DoesNotWrite()
        {
            PlayerProgressLocalSession session = await OpenAsync();
            _storage.WriteGate = NewGate();
            Task first = session.CheckpointAsync(Snapshot(1));
            using (CancellationTokenSource source = new CancellationTokenSource())
            {
                Task queued = session.CheckpointAsync(Snapshot(2), source.Token);
                source.Cancel();
                await ExpectFailure<OperationCanceledException>(queued);
            }
            _storage.WriteGate.SetResult(true);
            await first;
            Assert.That(_storage.Writes, Is.EqualTo(1));
        }

        [Test]
        public async Task CheckpointAsync_WhenWriteFails_DoesNotAdvanceCurrentRevision()
        {
            PlayerProgressLocalSession session = await OpenAsync();
            PlayerProgressCheckpoint first = await session.CheckpointAsync(Snapshot(1));
            _storage.FailWrite = true;
            await ExpectFailure<InvalidOperationException>(session.CheckpointAsync(Snapshot(2)));
            Assert.That(session.Current, Is.SameAs(first));
            _storage.FailWrite = false;
            PlayerProgressCheckpoint next = await session.CheckpointAsync(Snapshot(2));
            Assert.That(next.Revision, Is.EqualTo(2));
        }

        [Test]
        public async Task CheckpointAsync_WhenUnchanged_DoesNotWriteOrIncrementRevision()
        {
            PlayerProgressLocalSession session = await OpenAsync();
            PlayerProgressCheckpoint first = await session.CheckpointAsync(Snapshot(1));
            Assert.That(await session.CheckpointAsync(Snapshot(1)), Is.SameAs(first));
            Assert.That(_storage.Writes, Is.EqualTo(1));
        }

        [Test]
        public async Task AcknowledgeAsync_WhenNewerLocalSaveExists_KeepsItPendingAcrossRestart()
        {
            PlayerProgressLocalSession session = await OpenAsync();
            PlayerProgressCheckpoint upload = await session.CheckpointAsync(Snapshot(1));
            PlayerProgressCheckpoint newer = await session.CheckpointAsync(Snapshot(2));
            await session.AcknowledgeAsync(upload, "cloud-a");
            Assert.That(session.Current.IsPending, Is.True);
            Assert.That(session.Current.Revision, Is.EqualTo(newer.Revision));
            Assert.That(session.Current.AcknowledgedRevision, Is.EqualTo(upload.Revision));
            Assert.That(session.Current.CloudSnapshotId, Is.EqualTo(upload.Snapshot.Id));
            await session.CloseAsync();

            PlayerProgressLocalSession restored = await OpenAsync();
            Assert.That(restored.Current.IsPending, Is.True);
            Assert.That(restored.Current.CloudRevision, Is.EqualTo("cloud-a"));
            Assert.That(restored.Current.Snapshot.Sections[0].CopyPayload(), Is.EqualTo(new byte[] { 2 }));
            await restored.AcknowledgeAsync(restored.Current, "cloud-b");
            Assert.That(restored.Current.IsPending, Is.False);
            await ExpectFailure<ArgumentException>(restored.AcknowledgeAsync(newer, "foreign-session"));
        }

        [Test]
        public async Task AcknowledgeAsync_WhenOldBaselineCompletesLate_RejectsIt()
        {
            PlayerProgressLocalSession session = await OpenAsync();
            PlayerProgressCheckpoint first = await session.CheckpointAsync(Snapshot(1));
            PlayerProgressCheckpoint second = await session.CheckpointAsync(Snapshot(2));
            await session.AcknowledgeAsync(first, "cloud-a");
            await ExpectFailure<InvalidOperationException>(session.AcknowledgeAsync(second, "stale-base"));
            await ExpectFailure<InvalidOperationException>(session.AcknowledgeAsync(first, "duplicate"));
            Assert.That(session.Current.CloudRevision, Is.EqualTo("cloud-a"));
        }

        [Test]
        public async Task AcknowledgeAsync_WhenLocalCommitFails_PreservesPendingForReconciliation()
        {
            PlayerProgressLocalSession session = await OpenAsync();
            PlayerProgressCheckpoint first = await session.CheckpointAsync(Snapshot(1));
            _storage.FailWrite = true;
            await ExpectFailure<InvalidOperationException>(session.AcknowledgeAsync(first, "server-committed"));
            Assert.That(session.Current, Is.SameAs(first));
            Assert.That(session.Current.IsPending, Is.True);
        }

        [Test]
        public async Task OpenAsync_WhenChecksumOrSchemaIsInvalid_BlocksWritesWithoutOverwriting()
        {
            PlayerProgressLocalSession session = await OpenAsync();
            await session.CheckpointAsync(Snapshot(1));
            await session.CloseAsync();
            byte[] original = _storage.Values[session.Profile.StorageKey];
            JObject envelope = JObject.Parse(Encoding.UTF8.GetString(original));
            envelope["PayloadChecksum"] = "invalid";
            byte[] corrupted = Encoding.UTF8.GetBytes(envelope.ToString(Formatting.None));
            _storage.Values[session.Profile.StorageKey] = corrupted;
            PlayerProgressLocalSession broken = Session();
            Assert.That(await broken.OpenAsync(), Is.EqualTo(VersionedSaveLoadStatus.Corrupted));
            await ExpectFailure<InvalidOperationException>(broken.CheckpointAsync(Snapshot(9)));
            Assert.That(_storage.Values[session.Profile.StorageKey], Is.SameAs(corrupted));
            envelope = JObject.Parse(Encoding.UTF8.GetString(original));
            envelope["SchemaVersion"] = 999;
            _storage.Values[session.Profile.StorageKey] = Encoding.UTF8.GetBytes(envelope.ToString(Formatting.None));
            Assert.That(await Session().OpenAsync(), Is.EqualTo(VersionedSaveLoadStatus.NewerSchema));
        }

        [Test]
        public async Task OpenAsync_WhenEnvelopeIsCopiedToAnotherAccount_RejectsProfileMismatch()
        {
            PlayerProgressLocalSession session = await OpenAsync();
            await session.CheckpointAsync(Snapshot(1));
            _storage.Values[Profile("b").StorageKey] = _storage.Values[session.Profile.StorageKey];
            PlayerProgressLocalSession other = Session(Profile("b"));
            Assert.That(await other.OpenAsync(), Is.EqualTo(VersionedSaveLoadStatus.Corrupted));
            await ExpectFailure<InvalidOperationException>(other.CheckpointAsync(Snapshot(2)));
        }

        [Test]
        public async Task OpenAsync_WhenUnknownSectionExists_PreservesBytesAndSchema()
        {
            PlayerProgressLocalSession session = await OpenAsync();
            PlayerProgressSnapshot snapshot = new PlayerProgressSnapshot(Guid.NewGuid().ToString("N"),
                new[] { new PlayerProgressSection("future-feature", 77, new byte[] { 1, 2, 3 }) });
            await session.CheckpointAsync(snapshot);
            await session.CloseAsync();
            PlayerProgressLocalSession restored = await OpenAsync();
            Assert.That(restored.Current.Snapshot.Sections[0].SchemaVersion, Is.EqualTo(77));
            Assert.That(restored.Current.Snapshot.Sections[0].CopyPayload(), Is.EqualTo(new byte[] { 1, 2, 3 }));
        }

        [Test]
        public async Task CheckpointAsync_WhenSnapshotInvalid_RejectsBeforeStorageMutation()
        {
            PlayerProgressLocalSession session = Session(maximumPayloadBytes: 1);
            await session.OpenAsync();
            PlayerProgressSection section = new PlayerProgressSection("wallet", 1, new byte[] { 1, 2 });
            Assert.Throws<ArgumentException>(() => new PlayerProgressSnapshot(Guid.NewGuid().ToString("N"),
                new[] { section, section }));
            await ExpectFailure<ArgumentException>(session.CheckpointAsync(
                new PlayerProgressSnapshot(Guid.NewGuid().ToString("N"), new[] { section })));
            Assert.That(_storage.Writes, Is.Zero);
        }

        private PlayerProgressLocalSession Session(PlayerProgressProfile profile = null, int maximumPayloadBytes = 64)
        {
            return new PlayerProgressLocalSession(_save, profile ?? Profile("a"), maximumPayloadBytes);
        }

        private async Task<PlayerProgressLocalSession> OpenAsync()
        {
            PlayerProgressLocalSession session = Session();
            await session.OpenAsync();
            return session;
        }

        private static PlayerProgressSnapshot Snapshot(byte value)
        {
            return new PlayerProgressSnapshot(Guid.NewGuid().ToString("N"),
                new[] { new PlayerProgressSection("wallet", 1, new[] { value }) });
        }

        private static PlayerProgressProfile Profile(
            string subject, string environment = "test",
            PlayerProgressProfileKind kind = PlayerProgressProfileKind.Player)
        {
            return new PlayerProgressProfile(environment, "authority", subject, kind);
        }

        private static TaskCompletionSource<bool> NewGate()
        {
            return new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        }

        private static async Task ExpectFailure<TException>(Task task) where TException : Exception
        {
            try
            {
                await task;
            }
            catch (TException)
            {
                return;
            }
            Assert.Fail("Expected " + typeof(TException).Name);
        }

        private sealed class JsonSerializer : ISaveSerializer
        {
            public byte[] Serialize<TValue>(TValue value)
            {
                return Encoding.UTF8.GetBytes(JsonConvert.SerializeObject(value));
            }

            public TValue Deserialize<TValue>(byte[] data)
            {
                try
                {
                    return JsonConvert.DeserializeObject<TValue>(Encoding.UTF8.GetString(data));
                }
                catch (JsonException exception)
                {
                    throw new InvalidOperationException("Invalid test JSON.", exception);
                }
            }
        }

        private sealed class MemoryStorage : ISaveStorage
        {
            public Dictionary<string, byte[]> Values { get; } = new Dictionary<string, byte[]>();
            public TaskCompletionSource<bool> WriteGate { get; set; }
            public TaskCompletionSource<bool> ReadGate { get; set; }
            public bool FailWrite { get; set; }
            public int Writes { get; private set; }

            public async Task WriteAsync(string key, byte[] data, CancellationToken cancellationToken = default)
            {
                if (WriteGate != null)
                {
                    await WriteGate.Task;
                }
                if (FailWrite)
                {
                    throw new InvalidOperationException("Injected storage failure before commit.");
                }
                Values[key] = data;
                Writes++;
            }

            public async Task<byte[]> TryReadAsync(string key, CancellationToken cancellationToken = default)
            {
                if (ReadGate != null)
                {
                    await ReadGate.Task;
                }
                return Values.TryGetValue(key, out byte[] value) ? value : null;
            }

            public Task<byte[]> ReadAsync(string key, CancellationToken cancellationToken = default)
            {
                return TryReadAsync(key, cancellationToken);
            }

            public Task<bool> ExistsAsync(string key, CancellationToken cancellationToken = default)
            {
                return Task.FromResult(Values.ContainsKey(key));
            }

            public Task DeleteAsync(string key, CancellationToken cancellationToken = default)
            {
                throw new NotSupportedException();
            }

            public Task DeleteAllAsync(CancellationToken cancellationToken = default)
            {
                throw new NotSupportedException();
            }
        }
    }
}
