using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using NUnit.Framework;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Systems.Save;

namespace UnityArchitect.Systems.PlayerProgress.Tests
{
    [Property("UnityArchitect.NUnitContract", "ContextFree")]
    public sealed class PlayerProgressSessionTests
    {
        private IApplication _application;
        private MemoryStorage _storage;
        private JsonSerializer _serializer;
        private IVersionedSaveService _save;
        private PlayerProgressRegistry _registry;
        private PlayerProgressDataDefinition<InventoryData> _inventory;
        private PlayerProgressDataDefinition<MapProgressData> _map;
        private PlayerProgressSession _session;

        [SetUp]
        public void SetUp()
        {
            _storage = new MemoryStorage();
            _serializer = new JsonSerializer();
            ApplicationBuilder builder = new ApplicationBuilder();
            builder.Services.AddSingleton<ISaveStorage>(_storage);
            builder.Services.AddSingleton<ISaveSerializer>(_serializer);
            builder.Modules.Add(new SaveModule());
            _application = builder.Build();
            _save = _application.Services.GetRequiredService<IVersionedSaveService>();
            _inventory = InventoryDefinition();
            _map = new PlayerProgressDataDefinition<MapProgressData>("test.map", 1,
                () => new MapProgressData { Chapter = 1 }, data => data.Chapter < 1 ? "Invalid chapter." : null);
            _registry = Registry();
            _session = Session();
        }

        [TearDown]
        public void TearDown()
        {
            _application.Dispose();
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task CancelPreparedUploadAsync_WhenGameplayChanges_PreservesLocalAndCloudRevisions(bool durable)
        {
            _session = CloudSession();
            await _session.OpenAsync(true);
            PlayerProgressPendingUpload first = await _session.PrepareUploadAsync(_session.DurableCheckpoint,
                Guid.NewGuid().ToString("N"), Guid.NewGuid().ToString("N"), Encoding.UTF8.GetBytes("base"));
            PlayerProgressUploadSubmission sent = await _session.BeginUploadSubmissionAsync(first);
            sent.TryAcquireSend(out _);
            PlayerProgressCloudReference baseline = new PlayerProgressCloudReference(first.ProfileKey,
                first.CandidateId, first.SnapshotId, first.ContentHash, "base-lock");
            await _session.AcknowledgeUploadAsync(sent, first.OperationId, baseline);
            await _session.CommitAsync(CoinsDraft(10), true);
            PlayerProgressPendingUpload prepared = await _session.PrepareUploadAsync(_session.DurableCheckpoint,
                first.CandidateId, Guid.NewGuid().ToString("N"), Encoding.UTF8.GetBytes("update"), baseline);
            await _session.CommitAsync(CoinsDraft(99), durable);
            long revision = _session.Revision;
            await _session.CancelPreparedUploadAsync(prepared);
            Assert.That(_session.Revision, Is.EqualTo(revision));
            Assert.That(_session.Read(_inventory).Coins, Is.EqualTo(99));
            Assert.That(_session.IsDirty, Is.EqualTo(!durable));
            Assert.That(_session.DurableCheckpoint.CloudReference, Is.SameAs(baseline));
            Assert.That(_session.DurableCheckpoint.PendingUpload, Is.Null);
            await _session.CloseAsync();
            PlayerProgressSession reopened = CloudSession();
            await reopened.OpenAsync();
            Assert.That(reopened.Read(_inventory).Coins, Is.EqualTo(99));
            Assert.That(reopened.DurableCheckpoint.PendingUpload, Is.Null);
            await reopened.CloseAsync();
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task ReconcileConditionalUploadAsync_WhenGameplayChanges_PreservesOwnerRevision(bool durable)
        {
            _session = CloudSession();
            await _session.OpenAsync(true);
            PlayerProgressPendingUpload first = await _session.PrepareUploadAsync(_session.DurableCheckpoint,
                Guid.NewGuid().ToString("N"), Guid.NewGuid().ToString("N"), Encoding.UTF8.GetBytes("base"));
            PlayerProgressUploadSubmission sent = await _session.BeginUploadSubmissionAsync(first);
            sent.TryAcquireSend(out _);
            PlayerProgressCloudReference baseline = new PlayerProgressCloudReference(first.ProfileKey,
                first.CandidateId, first.SnapshotId, first.ContentHash, "base-lock");
            await _session.AcknowledgeUploadAsync(sent, first.OperationId, baseline);
            await _session.CommitAsync(CoinsDraft(10), true);
            PlayerProgressPendingUpload pending = await _session.PrepareUploadAsync(_session.DurableCheckpoint,
                first.CandidateId, Guid.NewGuid().ToString("N"), Encoding.UTF8.GetBytes("update"), baseline);
            PlayerProgressUploadSubmission update = await _session.BeginUploadSubmissionAsync(pending);
            update.TryAcquireSend(out _);
            await _session.CommitAsync(CoinsDraft(99), durable);
            long revision = _session.Revision;
            PlayerProgressCloudReference observed = new PlayerProgressCloudReference(pending.ProfileKey,
                pending.CandidateId, pending.SnapshotId, pending.ContentHash, "next-lock");
            await _session.ReconcileConditionalUploadAsync(
                new PlayerProgressConditionalUpdateProof(pending.OperationId, baseline, observed));
            Assert.That(_session.Revision, Is.EqualTo(revision));
            Assert.That(_session.IsDirty, Is.EqualTo(!durable));
            Assert.That(_session.Read(_inventory).Coins, Is.EqualTo(99));
            Assert.That(_session.DurableCheckpoint.PendingUpload, Is.Null);
            Assert.That(_session.DurableCheckpoint.CloudSnapshotId, Is.EqualTo(pending.SnapshotId));
            await _session.CloseAsync();
            PlayerProgressSession reopened = CloudSession();
            await reopened.OpenAsync();
            Assert.That(reopened.Read(_inventory).Coins, Is.EqualTo(99));
            Assert.That(reopened.DurableCheckpoint.PendingUpload, Is.Null);
            Assert.That(reopened.DurableCheckpoint.IsPending, Is.True);
            await reopened.CloseAsync();
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task TryCancelUnsubmittedUploadAsync_WhenGameplayChanges_PreservesOwnerData(bool flush)
        {
            _session = CloudSession();
            await _session.OpenAsync(true);
            PlayerProgressPendingUpload prepared = await _session.PrepareUploadAsync(_session.DurableCheckpoint,
                Guid.NewGuid().ToString("N"), Guid.NewGuid().ToString("N"), Encoding.UTF8.GetBytes("envelope"));
            PlayerProgressUploadSubmission submission = await _session.BeginUploadSubmissionAsync(prepared);
            await _session.CommitAsync(CoinsDraft(99), flush);
            long revision = _session.Revision;
            PlayerProgressCheckpoint durable = _session.DurableCheckpoint;
            Assert.That(await _session.TryCancelUnsubmittedUploadAsync(submission), Is.True);
            Assert.That(_session.Revision, Is.EqualTo(revision));
            Assert.That(_session.Read(_inventory).Coins, Is.EqualTo(99));
            Assert.That(_session.IsDirty, Is.EqualTo(!flush));
            Assert.That(_session.DurableCheckpoint.PendingUpload, Is.Null);
            Assert.That(_session.DurableCheckpoint.Snapshot, Is.SameAs(durable.Snapshot));
            Assert.That(_session.DurableCheckpoint.AcknowledgedRevision, Is.EqualTo(durable.AcknowledgedRevision));
            Assert.That(submission.TryAcquireSend(out _), Is.False);
            await _session.CloseAsync();
            PlayerProgressSession reopened = CloudSession();
            await reopened.OpenAsync();
            Assert.That(reopened.Read(_inventory).Coins, Is.EqualTo(99));
            Assert.That(reopened.DurableCheckpoint.PendingUpload, Is.Null);
            await reopened.CloseAsync();
        }

        [Test]
        public async Task TryCancelUnsubmittedUploadAsync_WhenOwnerClosed_RejectsCleanup()
        {
            _session = CloudSession();
            await _session.OpenAsync(true);
            PlayerProgressPendingUpload prepared = await _session.PrepareUploadAsync(_session.DurableCheckpoint,
                Guid.NewGuid().ToString("N"), Guid.NewGuid().ToString("N"), Encoding.UTF8.GetBytes("envelope"));
            PlayerProgressUploadSubmission submission = await _session.BeginUploadSubmissionAsync(prepared);
            await _session.CloseAsync();
            await ExpectFailure<ObjectDisposedException>(_session.TryCancelUnsubmittedUploadAsync(submission));
            Assert.That(_session.DurableCheckpoint.PendingUpload, Is.Not.Null);
        }

        [Test]
        public async Task PrepareUpload_WhenOwnerBudgetIsLarger_ReopensExactFrozenBytes()
        {
            PlayerProgressProfile profile = new PlayerProgressProfile("test", "custom", "player",
                PlayerProgressProfileKind.Player);
            _session = new PlayerProgressSession(Registry(), _save, profile, 256 * 1024);
            await _session.OpenAsync(true);
            byte[] bytes = Encoding.UTF8.GetBytes(new string('x', 200 * 1024));
            PlayerProgressPendingUpload pending = await _session.PrepareUploadAsync(_session.DurableCheckpoint,
                Guid.NewGuid().ToString("N"), Guid.NewGuid().ToString("N"), bytes);
            bytes[0] = (byte)'z';
            await _session.BeginUploadSubmissionAsync(pending);
            await _session.CloseAsync();
            _session = new PlayerProgressSession(Registry(), _save, profile, 256 * 1024);
            Assert.That((await _session.OpenAsync()).Success, Is.True);
            Assert.That(_session.DurableCheckpoint.PendingUpload.CopyEnvelope()[0], Is.EqualTo((byte)'x'));
            Assert.That(_session.DurableCheckpoint.PendingUpload.EnvelopeSize, Is.EqualTo(200 * 1024));
            await _session.CloseAsync();
        }

        [Test]
        public async Task CommitAsync_WhenTwoSectionsChange_SavesAndReopensCoherentFeatureData()
        {
            Assert.That((await _session.OpenAsync()).Status, Is.EqualTo(PlayerProgressCommitStatus.NotFound));
            Assert.That(_storage.Writes, Is.Zero);
            Assert.That((await _session.OpenAsync(true)).Success, Is.True);
            PlayerProgressDraft draft = _session.BeginEdit();
            draft.Set(_inventory, new InventoryData { Coins = 75, Keys = 2, Items = new[] { 7, 8 } });
            draft.Set(_map, new MapProgressData { Chapter = 3 });
            Assert.That((await _session.CommitAsync(draft, true)).Success, Is.True);
            Assert.That(_session.Read(_inventory).Coins, Is.EqualTo(75));
            Assert.That(_session.Read(_map).Chapter, Is.EqualTo(3));
            Assert.That(_session.IsDirty, Is.False);
            Assert.That((await _session.OpenAsync(true)).Status, Is.EqualTo(PlayerProgressCommitStatus.Unchanged));
            await _session.CloseAsync();
            PlayerProgressSession reopened = Session();
            Assert.That((await reopened.OpenAsync()).Success, Is.True);
            Assert.That(reopened.Read(_inventory).Items, Is.EqualTo(new[] { 7, 8 }));
            Assert.That(reopened.Read(_map).Chapter, Is.EqualTo(3));
            await reopened.CloseAsync();
        }

        [Test]
        public async Task CommitAsync_WhenNestedInputAndReadsAreMutated_DoesNotLeakOwnedState()
        {
            await _session.OpenAsync(true);
            PlayerProgressDraft draft = _session.BeginEdit();
            InventoryData input = new InventoryData { Coins = 4, Items = new[] { 8, 9 } };
            draft.Set(_inventory, input);
            input.Coins = 999;
            input.Items[0] = 999;
            InventoryData detached = draft.Read(_inventory);
            detached.Items[1] = 999;
            await _session.CommitAsync(draft, true);
            InventoryData read = _session.Read(_inventory);
            Assert.That(read.Coins, Is.EqualTo(4));
            Assert.That(read.Items, Is.EqualTo(new[] { 8, 9 }));
            read.Items[0] = 1000;
            Assert.That(_session.Read(_inventory).Items, Is.EqualTo(new[] { 8, 9 }));
        }

        [Test]
        public async Task Read_WhenOnlyOneSectionRequested_DoesNotSerializeProfileOrDecodeOtherSections()
        {
            await _session.OpenAsync(true);
            _serializer.Serializations = 0;
            _serializer.Deserializations = 0;
            _session.Read(_map);
            long revision = _session.Revision;
            Assert.That(revision, Is.EqualTo(1));
            Assert.That(_serializer.Serializations, Is.Zero);
            Assert.That(_serializer.Deserializations, Is.EqualTo(1));
        }

        [Test]
        public async Task CommitAsync_WhenCrossSectionRuleFails_PublishesNothingAndWritesNothing()
        {
            await _session.OpenAsync(true);
            PlayerProgressDraft draft = _session.BeginEdit();
            draft.Set(_inventory, new InventoryData { Coins = 80 });
            draft.Set(_map, new MapProgressData { Chapter = 3 });
            PlayerProgressCommitResult result = await _session.CommitAsync(draft, true);
            Assert.That(result.Status, Is.EqualTo(PlayerProgressCommitStatus.InvalidData));
            Assert.That(result.Preparation.Error, Is.EqualTo("More keys are required for this chapter."));
            Assert.That(_session.Read(_inventory).Coins, Is.Zero);
            Assert.That(_session.Read(_map).Chapter, Is.EqualTo(1));
            Assert.That(_session.Revision, Is.EqualTo(1));
            Assert.That(_storage.Writes, Is.EqualTo(1));
        }

        [Test]
        public async Task CommitAsync_WhenSectionInvalid_RejectsBeforePersistence()
        {
            await _session.OpenAsync(true);
            PlayerProgressDraft draft = _session.BeginEdit();
            draft.Set(_inventory, new InventoryData { Coins = -1 });
            PlayerProgressCommitResult result = await _session.CommitAsync(draft, false);
            Assert.That(result.Status, Is.EqualTo(PlayerProgressCommitStatus.InvalidData));
            Assert.That(result.Preparation.SectionId, Is.EqualTo(_inventory.Id));
            Assert.That(_session.Revision, Is.EqualTo(1));
            Assert.That(_session.IsDirty, Is.False);
        }

        [Test]
        public async Task CommitAsync_WhenCriticalStorageFails_KeepsRuntimeAndCheckpointUnchanged()
        {
            await _session.OpenAsync(true);
            PlayerProgressCheckpoint before = _session.DurableCheckpoint;
            _storage.FailWrite = true;
            await ExpectFailure<InvalidOperationException>(_session.CommitAsync(CoinsDraft(25), true));
            Assert.That(_session.Read(_inventory).Coins, Is.Zero);
            Assert.That(_session.Revision, Is.EqualTo(1));
            Assert.That(_session.DurableCheckpoint, Is.SameAs(before));
            _storage.FailWrite = false;
            Assert.That((await _session.CommitAsync(CoinsDraft(25), true)).Success, Is.True);
        }

        [Test]
        public async Task CommitAsync_WhenNoncritical_IsDirtyUntilFlushAndDoesNotWriteOnNoOp()
        {
            await _session.OpenAsync(true);
            await _session.CommitAsync(CoinsDraft(5), false);
            Assert.That(_session.Read(_inventory).Coins, Is.EqualTo(5));
            Assert.That(_session.IsDirty, Is.True);
            Assert.That(_session.DurableRuntimeRevision, Is.EqualTo(1));
            Assert.That(_session.DurableCheckpoint.Revision, Is.EqualTo(1));
            await _session.CommitAsync(CoinsDraft(6), false);
            Assert.That(_session.Revision, Is.EqualTo(3));
            await _session.FlushAsync();
            Assert.That(_session.IsDirty, Is.False);
            Assert.That(_session.DurableRuntimeRevision, Is.EqualTo(3));
            Assert.That(_session.DurableCheckpoint.Revision, Is.EqualTo(2));
            Assert.That((await _session.CommitAsync(CoinsDraft(6), true)).Status,
                Is.EqualTo(PlayerProgressCommitStatus.Unchanged));
            Assert.That((await _session.FlushAsync()).Status, Is.EqualTo(PlayerProgressCommitStatus.Unchanged));
            Assert.That(_storage.Writes, Is.EqualTo(2));
        }

        [Test]
        public async Task CommitAsync_WhenSameDataIsDirty_CriticalNoOpStillFlushes()
        {
            await _session.OpenAsync(true);
            await _session.CommitAsync(CoinsDraft(5), false);
            Assert.That((await _session.CommitAsync(CoinsDraft(5), true)).Status,
                Is.EqualTo(PlayerProgressCommitStatus.Unchanged));
            Assert.That(_session.IsDirty, Is.False);
            Assert.That(_storage.Writes, Is.EqualTo(2));
        }

        [Test]
        public async Task CommitAsync_WhenOldDraftOrAnotherProfile_RejectsWithoutOverwrite()
        {
            await _session.OpenAsync(true);
            PlayerProgressDraft stale = CoinsDraft(90);
            await _session.CommitAsync(CoinsDraft(10), false);
            Assert.That((await _session.CommitAsync(stale, true)).Status,
                Is.EqualTo(PlayerProgressCommitStatus.StaleDraft));
            PlayerProgressSession other = Session(subject: "other");
            await other.OpenAsync(true);
            Assert.That((await other.CommitAsync(_session.BeginEdit(), true)).Status,
                Is.EqualTo(PlayerProgressCommitStatus.StaleDraft));
            Assert.That(other.Read(_inventory).Coins, Is.Zero);
            await other.CloseAsync();
        }

        [Test]
        public async Task CommitAsync_WhenQueuedThenCanceled_DoesNotPublishAndFreezesSubmittedDraft()
        {
            await _session.OpenAsync(true);
            PlayerProgressDraft firstDraft = CoinsDraft(10);
            PlayerProgressDraft queuedDraft = CoinsDraft(90);
            _storage.WriteGate = NewGate();
            Task first = _session.CommitAsync(firstDraft, true);
            Assert.Throws<InvalidOperationException>(() => firstDraft.Set(_inventory, new InventoryData()));
            using (CancellationTokenSource source = new CancellationTokenSource())
            {
                Task queued = _session.CommitAsync(queuedDraft, true, source.Token);
                source.Cancel();
                await ExpectFailure<OperationCanceledException>(queued);
            }
            _storage.WriteGate.SetResult(true);
            await first;
            Assert.That(_session.Read(_inventory).Coins, Is.EqualTo(10));
            Assert.That(_storage.Writes, Is.EqualTo(2));
        }

        [Test]
        public async Task CommitAsync_WhenStorageCommitsAfterCancellation_PublishesCommittedCandidate()
        {
            await _session.OpenAsync(true);
            using (CancellationTokenSource source = new CancellationTokenSource())
            {
                _storage.WriteGate = NewGate();
                Task<PlayerProgressCommitResult> writing = _session.CommitAsync(CoinsDraft(12), true, source.Token);
                source.Cancel();
                _storage.WriteGate.SetResult(true);
                Assert.That((await writing).Success, Is.True);
            }
            Assert.That(_session.Read(_inventory).Coins, Is.EqualTo(12));
            Assert.That(_session.IsDirty, Is.False);
        }

        [Test]
        public async Task CloseAsync_WhenWriteIsRunning_DrainsItRejectsQueuedWorkAndReopensLatest()
        {
            await _session.OpenAsync(true);
            PlayerProgressDraft queued = CoinsDraft(55);
            _storage.WriteGate = NewGate();
            Task writing = _session.CommitAsync(CoinsDraft(12), true);
            Task<PlayerProgressCommitResult> waiting = _session.CommitAsync(queued, true);
            Task closing = _session.CloseAsync();
            Assert.That(closing.IsCompleted, Is.False);
            _storage.WriteGate.SetResult(true);
            await writing;
            Assert.That((await waiting).Status, Is.EqualTo(PlayerProgressCommitStatus.Closed));
            await closing;
            await _session.CloseAsync();
            Assert.Throws<ObjectDisposedException>(() => _session.Read(_inventory));
            PlayerProgressSession reopened = Session();
            await reopened.OpenAsync();
            Assert.That(reopened.Read(_inventory).Coins, Is.EqualTo(12));
            await reopened.CloseAsync();
        }

        [Test]
        public async Task CloseAsync_WhenDirtyFlushFails_RefusesClosureAndSupportsRetry()
        {
            await _session.OpenAsync(true);
            await _session.CommitAsync(CoinsDraft(8), false);
            _storage.FailWrite = true;
            await ExpectFailure<InvalidOperationException>(_session.CloseAsync());
            Assert.That(_session.Read(_inventory).Coins, Is.EqualTo(8));
            Assert.That(_session.IsDirty, Is.True);
            _storage.FailWrite = false;
            await _session.CloseAsync();
            PlayerProgressSession reopened = Session();
            await reopened.OpenAsync();
            Assert.That(reopened.Read(_inventory).Coins, Is.EqualTo(8));
            await reopened.CloseAsync();
        }

        [Test]
        public async Task OpenAsync_WhenRequiredSectionMissing_DoesNotTreatExistingSaveAsNewPlayer()
        {
            await SeedAsync(new[] { Encode(_inventory.Id, new InventoryData()) });
            byte[] saved = _storage.Values[Profile().StorageKey];
            PlayerProgressCommitResult result = await _session.OpenAsync(true);
            Assert.That(result.Status, Is.EqualTo(PlayerProgressCommitStatus.InvalidData));
            Assert.That(result.Preparation.Status, Is.EqualTo(PlayerProgressPreparationStatus.MissingSection));
            Assert.That(_session.Revision, Is.Zero);
            Assert.That(_storage.Values[Profile().StorageKey], Is.SameAs(saved));
            Assert.Throws<InvalidOperationException>(() => _session.BeginEdit());
        }

        [Test]
        public async Task OpenAsync_WhenJournalCorrupt_DoesNotResetEvenWithInitializationEnabled()
        {
            _storage.Values[Profile().StorageKey] = Encoding.UTF8.GetBytes("not-json");
            PlayerProgressCommitResult result = await _session.OpenAsync(true);
            Assert.That(result.Status, Is.EqualTo(PlayerProgressCommitStatus.LoadRejected));
            Assert.That(result.LoadStatus, Is.EqualTo(VersionedSaveLoadStatus.Corrupted));
            Assert.That(_storage.Writes, Is.Zero);
        }

        [Test]
        public async Task CommitAsync_WhenUnknownSectionExists_PreservesItThroughTypedEditAndReopen()
        {
            await SeedAsync(new[]
            {
                Encode(_inventory.Id, new InventoryData()), Encode(_map.Id, new MapProgressData { Chapter = 1 }),
                new PlayerProgressSection("future.opaque", 77, new byte[] { 1, 4, 8 })
            });
            await _session.OpenAsync();
            await _session.CommitAsync(CoinsDraft(15), true);
            await _session.CloseAsync();
            PlayerProgressSession reopened = Session();
            await reopened.OpenAsync();
            PlayerProgressSection unknown = Find(reopened.DurableCheckpoint.Snapshot, "future.opaque");
            Assert.That(unknown.SchemaVersion, Is.EqualTo(77));
            Assert.That(unknown.CopyPayload(), Is.EqualTo(new byte[] { 1, 4, 8 }));
            await reopened.CloseAsync();
        }

        [Test]
        public async Task Register_WhenThirdIndependentTypeAdded_RequiresOnlyDefinitionAndUsesSameSavePath()
        {
            PlayerProgressDataDefinition<CollectionData> collection = new PlayerProgressDataDefinition<CollectionData>(
                "test.collection", 1, () => new CollectionData(), data => data.Owned == null ? "Missing set." : null);
            PlayerProgressRegistry expanded = Registry();
            expanded.Register(collection);
            PlayerProgressSession session = Session(expanded, "extended");
            await session.OpenAsync(true);
            PlayerProgressDraft draft = session.BeginEdit();
            CollectionData data = draft.Read(collection);
            data.Owned.Add("weapon.a", new[] { 3, 4 });
            draft.Set(collection, data);
            data.Owned["weapon.a"][0] = 999;
            await session.CommitAsync(draft, true);
            await session.CloseAsync();
            PlayerProgressSession reopened = Session(expanded, "extended");
            await reopened.OpenAsync();
            Assert.That(reopened.Read(collection).Owned["weapon.a"], Is.EqualTo(new[] { 3, 4 }));
            Assert.That(expanded.Sections.Count, Is.EqualTo(3));
            await reopened.CloseAsync();
        }

        [Test]
        public async Task OpenAsync_WhenMigrationDeclared_ValidatesAndPersistsBeforeRead()
        {
            await SeedAsync(new[]
            {
                Encode(_inventory.Id, new InventoryData { Coins = 9 }),
                Encode(_map.Id, new MapProgressData { Chapter = 1 })
            });
            PlayerProgressDataDefinition<InventoryData> upgraded = new PlayerProgressDataDefinition<InventoryData>(
                _inventory.Id, 2, () => new InventoryData(), data => data.Coins < 0 ? "Invalid coins." : null,
                migrate: section => new PlayerProgressSection(section.Id, 2, section.CopyPayload()));
            PlayerProgressRegistry registry = new PlayerProgressRegistry(_serializer, 8192, snapshot => null);
            registry.Register(upgraded);
            registry.Register(_map);
            PlayerProgressSession session = Session(registry);
            Assert.That((await session.OpenAsync()).Success, Is.True);
            Assert.That(session.Read(upgraded).Coins, Is.EqualTo(9));
            Assert.That(Find(session.DurableCheckpoint.Snapshot, _inventory.Id).SchemaVersion, Is.EqualTo(2));
            Assert.That(_storage.Writes, Is.EqualTo(2));
            await session.CloseAsync();
        }

        [Test]
        public async Task OpenAsync_WhenOptionalSectionAbsent_DoesNotManufactureDefaults()
        {
            await SeedAsync(new[] { Encode(_inventory.Id, new InventoryData()) });
            PlayerProgressDataDefinition<MapProgressData> optional = new PlayerProgressDataDefinition<MapProgressData>(
                _map.Id, 1, () => throw new InvalidOperationException("Must not initialize an existing save."),
                data => null, isRequired: false);
            PlayerProgressRegistry registry = new PlayerProgressRegistry(_serializer, 8192, snapshot => null);
            registry.Register(_inventory);
            registry.Register(optional);
            PlayerProgressSession session = Session(registry);
            Assert.That((await session.OpenAsync(true)).Success, Is.True);
            Assert.Throws<KeyNotFoundException>(() => session.Read(optional));
            Assert.That(_storage.Writes, Is.EqualTo(1));
            await session.CloseAsync();
        }

        [Test]
        public async Task CommitAsync_WhenCompetingDraftWaits_RechecksRevisionAndKeepsCapturedReadsCoherent()
        {
            await _session.OpenAsync(true);
            PlayerProgressDraft capturedRead = _session.BeginEdit();
            PlayerProgressDraft winner = CoinsDraft(30);
            InventoryData inventory = winner.Read(_inventory);
            inventory.Keys = 2;
            winner.Set(_inventory, inventory);
            winner.Set(_map, new MapProgressData { Chapter = 3 });
            PlayerProgressDraft loser = CoinsDraft(99);
            _storage.WriteGate = NewGate();
            Task<PlayerProgressCommitResult> writing = _session.CommitAsync(winner, true);
            Task<PlayerProgressCommitResult> queued = _session.CommitAsync(loser, true);
            Assert.That(_session.Read(_inventory).Coins, Is.Zero);
            Assert.That(_session.Read(_map).Chapter, Is.EqualTo(1));
            _storage.WriteGate.SetResult(true);
            Assert.That((await writing).Success, Is.True);
            Assert.That((await queued).Status, Is.EqualTo(PlayerProgressCommitStatus.StaleDraft));
            Assert.That(capturedRead.Read(_inventory).Coins, Is.Zero);
            Assert.That(capturedRead.Read(_map).Chapter, Is.EqualTo(1));
            Assert.That(_session.Read(_inventory).Coins, Is.EqualTo(30));
            Assert.That(_session.Read(_map).Chapter, Is.EqualTo(3));
            Assert.That(_storage.Writes, Is.EqualTo(2));
        }

        [Test]
        public async Task OpenAsync_WhenMigrationWriteFails_KeepsOriginalSaveAndDoesNotExposeMigratedState()
        {
            await SeedAsync(new[] { Encode(_inventory.Id, new InventoryData { Coins = 9 }) });
            byte[] original = _storage.Values[Profile().StorageKey];
            PlayerProgressDataDefinition<InventoryData> upgraded = new PlayerProgressDataDefinition<InventoryData>(
                _inventory.Id, 2, () => new InventoryData(), data => null,
                migrate: section => new PlayerProgressSection(section.Id, 2, section.CopyPayload()));
            PlayerProgressRegistry registry = new PlayerProgressRegistry(_serializer, 8192, snapshot => null);
            registry.Register(upgraded);
            PlayerProgressSession session = Session(registry);
            _storage.FailWrite = true;
            await ExpectFailure<InvalidOperationException>(session.OpenAsync());
            Assert.That(session.Revision, Is.Zero);
            Assert.Throws<InvalidOperationException>(() => session.Read(upgraded));
            Assert.That(_storage.Values[Profile().StorageKey], Is.SameAs(original));
            _storage.FailWrite = false;
            Assert.That((await session.OpenAsync()).Success, Is.True);
            Assert.That(session.Read(upgraded).Coins, Is.EqualTo(9));
            await session.CloseAsync();
        }

        [Test]
        public async Task OpenAsync_WhenCloseStartsDuringRead_DoesNotInitializeOrPublish()
        {
            _storage.ReadGate = NewGate();
            Task<PlayerProgressCommitResult> opening = _session.OpenAsync(true);
            Task closing = _session.CloseAsync();
            _storage.ReadGate.SetResult(true);
            Assert.That((await opening).Status, Is.EqualTo(PlayerProgressCommitStatus.Closed));
            await closing;
            Assert.That(_session.Revision, Is.Zero);
            Assert.That(_storage.Writes, Is.Zero);
            Assert.That((await _session.OpenAsync(true)).Status, Is.EqualTo(PlayerProgressCommitStatus.Closed));
        }

        [Test]
        public void Register_WhenDuplicateOrSealed_RejectsAmbiguousComposition()
        {
            PlayerProgressRegistry registry = Registry();
            Assert.Throws<ArgumentException>(() => registry.Register(InventoryDefinition()));
            registry.Seal();
            registry.Seal();
            Assert.Throws<InvalidOperationException>(() => registry.Register(InventoryDefinition()));
        }

        [Test]
        public async Task Read_WhenSameIdHasUnregisteredDefinition_RejectsTypeSubstitution()
        {
            await _session.OpenAsync(true);
            Assert.Throws<ArgumentException>(() => _session.Read(InventoryDefinition()));
        }

        [Test]
        public async Task ReplaceWith_WhenCommitted_ReplacesAllSectionsAndReopensWithoutMixingLocalData()
        {
            await SeedAsync(new[]
            {
                Encode(_inventory.Id, new InventoryData { Coins = 9 }),
                Encode(_map.Id, new MapProgressData { Chapter = 1 }),
                new PlayerProgressSection("local.opaque", 7, new byte[] { 9 })
            });
            await _session.OpenAsync();
            PlayerProgressDraft draft = CoinsDraft(999);
            PlayerProgressSnapshot source = Replacement(75, 2, 3,
                new PlayerProgressSection("future.opaque", 77, new byte[] { 1, 4, 8 }));
            draft.ReplaceWith(source);
            Assert.That(draft.Read(_inventory).Coins, Is.EqualTo(75));
            Assert.That(_session.Read(_inventory).Coins, Is.EqualTo(9));
            Assert.That((await _session.CommitAsync(draft, true)).Success, Is.True);
            await _session.CloseAsync();
            PlayerProgressSession reopened = Session();
            await reopened.OpenAsync();
            Assert.That(reopened.Read(_inventory).Coins, Is.EqualTo(75));
            Assert.That(reopened.Read(_map).Chapter, Is.EqualTo(3));
            Assert.That(reopened.DurableCheckpoint.Snapshot.Sections.Count, Is.EqualTo(3));
            PlayerProgressSection opaque = Find(reopened.DurableCheckpoint.Snapshot, "future.opaque");
            Assert.That(opaque.SchemaVersion, Is.EqualTo(77));
            Assert.That(opaque.CopyPayload(), Is.EqualTo(new byte[] { 1, 4, 8 }));
            Assert.That(source.Sections.Count, Is.EqualTo(3));
            await reopened.CloseAsync();
        }

        [Test]
        public async Task ReplaceWith_WhenLocalEditOccursDuringDownload_RejectsOriginalDraft()
        {
            await _session.OpenAsync(true);
            PlayerProgressDraft download = _session.BeginEdit();
            await _session.CommitAsync(CoinsDraft(12), false);
            download.ReplaceWith(Replacement(90, 2, 3));
            Assert.That((await _session.CommitAsync(download, true)).Status,
                Is.EqualTo(PlayerProgressCommitStatus.StaleDraft));
            Assert.That(_session.Read(_inventory).Coins, Is.EqualTo(12));
            Assert.That(_session.Read(_map).Chapter, Is.EqualTo(1));
            Assert.That(_session.IsDirty, Is.True);
            Assert.That(_storage.Writes, Is.EqualTo(1));
            await _session.CloseAsync();
        }

        [TestCase("missing", PlayerProgressPreparationStatus.MissingSection)]
        [TestCase("newer", PlayerProgressPreparationStatus.NewerSchema)]
        [TestCase("malformed", PlayerProgressPreparationStatus.InvalidData)]
        [TestCase("inconsistent", PlayerProgressPreparationStatus.InvalidData)]
        [TestCase("oversized", PlayerProgressPreparationStatus.PayloadTooLarge)]
        public async Task ReplaceWith_WhenCandidateRejected_PreservesRuntimeAndDurableData(
            string scenario, PlayerProgressPreparationStatus expected)
        {
            await _session.OpenAsync(true);
            PlayerProgressCheckpoint original = _session.DurableCheckpoint;
            PlayerProgressSnapshot source = Replacement(55, 0, 2);
            if (scenario == "missing")
            {
                source = new PlayerProgressSnapshot(Guid.NewGuid().ToString("N"),
                    new[] { Encode(_inventory.Id, new InventoryData()) });
            }
            else if (scenario == "newer" || scenario == "malformed")
            {
                source = new PlayerProgressSnapshot(Guid.NewGuid().ToString("N"), new[]
                {
                    new PlayerProgressSection(_inventory.Id, scenario == "newer" ? 2 : 1,
                        Encoding.UTF8.GetBytes("not-json")),
                    Encode(_map.Id, new MapProgressData { Chapter = 1 })
                });
            }
            else if (scenario == "oversized")
            {
                source = Replacement(55, 0, 1, new PlayerProgressSection("opaque.large", 1, new byte[8192]));
            }
            PlayerProgressDraft draft = _session.BeginEdit();
            draft.ReplaceWith(source);
            PlayerProgressCommitResult result = await _session.CommitAsync(draft, true);
            Assert.That(result.Status, Is.EqualTo(PlayerProgressCommitStatus.InvalidData));
            Assert.That(result.Preparation.Status, Is.EqualTo(expected));
            Assert.That(_session.Revision, Is.EqualTo(1));
            Assert.That(_session.Read(_inventory).Coins, Is.Zero);
            Assert.That(_session.DurableCheckpoint, Is.SameAs(original));
            Assert.That(_storage.Writes, Is.EqualTo(1));
            await _session.CloseAsync();
        }

        [Test]
        public async Task ReplaceWith_WhenWriteFails_PreservesOldDataAndAllowsFreshRetry()
        {
            await _session.OpenAsync(true);
            PlayerProgressCheckpoint original = _session.DurableCheckpoint;
            PlayerProgressSnapshot source = Replacement(55, 1, 2);
            PlayerProgressDraft draft = _session.BeginEdit();
            draft.ReplaceWith(source);
            _storage.FailWrite = true;
            await ExpectFailure<InvalidOperationException>(_session.CommitAsync(draft, true));
            Assert.That(_session.Revision, Is.EqualTo(1));
            Assert.That(_session.Read(_inventory).Coins, Is.Zero);
            Assert.That(_session.DurableCheckpoint, Is.SameAs(original));
            _storage.FailWrite = false;
            PlayerProgressDraft retry = _session.BeginEdit();
            retry.ReplaceWith(source);
            Assert.That((await _session.CommitAsync(retry, true)).Success, Is.True);
            Assert.That(_session.Read(_inventory).Coins, Is.EqualTo(55));
            await _session.CloseAsync();
        }

        [Test]
        public async Task ReplaceWith_WhenSubmitted_FreezesReplacementAndLaterTypedEdits()
        {
            await _session.OpenAsync(true);
            PlayerProgressDraft draft = _session.BeginEdit();
            draft.ReplaceWith(Replacement(55, 1, 2));
            draft.Set(_inventory, new InventoryData { Coins = 60, Keys = 1 });
            _storage.WriteGate = NewGate();
            Task<PlayerProgressCommitResult> writing = _session.CommitAsync(draft, true);
            try
            {
                Assert.Throws<InvalidOperationException>(() => draft.ReplaceWith(Replacement(90, 2, 3)));
                Assert.Throws<InvalidOperationException>(() => draft.Set(_inventory, new InventoryData()));
                Assert.That(_session.Read(_inventory).Coins, Is.Zero);
            }
            finally
            {
                _storage.WriteGate.SetResult(true);
            }
            Assert.That((await writing).Success, Is.True);
            Assert.That(_session.Read(_inventory).Coins, Is.EqualTo(60));
            Assert.That(_session.Read(_map).Chapter, Is.EqualTo(2));
            await _session.CloseAsync();
        }

        [Test]
        public async Task ReplaceWith_WhenNullOrUnchanged_DoesNotWriteOrChangeRevision()
        {
            await _session.OpenAsync(true);
            PlayerProgressDraft draft = _session.BeginEdit();
            Assert.Throws<ArgumentNullException>(() => draft.ReplaceWith(null));
            draft.ReplaceWith(Replacement(0, 0, 1));
            Assert.That((await _session.CommitAsync(draft, true)).Status,
                Is.EqualTo(PlayerProgressCommitStatus.Unchanged));
            Assert.That(_session.Revision, Is.EqualTo(1));
            Assert.That(_storage.Writes, Is.EqualTo(1));
            await _session.CloseAsync();
        }

        [Test]
        public async Task ReplaceWith_WhenCommittedToDifferentSession_RejectsProfileSubstitution()
        {
            await _session.OpenAsync(true);
            PlayerProgressDraft draft = _session.BeginEdit();
            draft.ReplaceWith(Replacement(90, 2, 3));
            PlayerProgressSession other = Session(subject: "other");
            await other.OpenAsync(true);
            Assert.That((await other.CommitAsync(draft, true)).Status,
                Is.EqualTo(PlayerProgressCommitStatus.StaleDraft));
            Assert.That(other.Read(_inventory).Coins, Is.Zero);
            Assert.That(_session.Read(_inventory).Coins, Is.Zero);
            Assert.That(_storage.Writes, Is.EqualTo(2));
            await other.CloseAsync();
            await _session.CloseAsync();
        }

        [Test]
        public async Task PrepareUploadAsync_WhenNewerGameplayCommits_PreservesPendingAcrossOwnerCloseAndReopen()
        {
            _session = CloudSession();
            await _session.OpenAsync(true);
            PlayerProgressCheckpoint captured = _session.DurableCheckpoint;
            PlayerProgressPendingUpload prepared = await _session.PrepareUploadAsync(captured,
                Guid.NewGuid().ToString("N"), Guid.NewGuid().ToString("N"), Encoding.UTF8.GetBytes("old-envelope"));
            PlayerProgressUploadSubmission submission = await _session.BeginUploadSubmissionAsync(prepared);
            Assert.That(submission.TryAcquireSend(out _), Is.True);
            await _session.CommitAsync(CoinsDraft(50), false);
            Assert.That(_session.IsDirty, Is.True);
            await _session.CloseAsync();
            PlayerProgressSession reopened = CloudSession();
            await reopened.OpenAsync();
            Assert.That(reopened.Read(_inventory).Coins, Is.EqualTo(50));
            Assert.That(reopened.DurableCheckpoint.PendingUpload.CopyEnvelope(),
                Is.EqualTo(Encoding.UTF8.GetBytes("old-envelope")));
            await ExpectFailure<InvalidOperationException>(reopened.BeginUploadSubmissionAsync(
                reopened.DurableCheckpoint.PendingUpload));
            await reopened.CloseAsync();
        }

        [Test]
        public async Task AcknowledgeUploadAsync_WhenRuntimeIsDirty_DoesNotAcknowledgeUnsavedGameplay()
        {
            _session = CloudSession();
            await _session.OpenAsync(true);
            PlayerProgressPendingUpload prepared = await _session.PrepareUploadAsync(_session.DurableCheckpoint,
                Guid.NewGuid().ToString("N"), Guid.NewGuid().ToString("N"), Encoding.UTF8.GetBytes("old-envelope"));
            PlayerProgressUploadSubmission submission = await _session.BeginUploadSubmissionAsync(prepared);
            submission.TryAcquireSend(out _);
            await _session.CommitAsync(CoinsDraft(99), false);
            PlayerProgressCloudReference reference = new PlayerProgressCloudReference(prepared.ProfileKey,
                prepared.CandidateId, prepared.SnapshotId, prepared.ContentHash, "lock-1");
            await _session.ObserveUploadAsync(prepared.OperationId, reference);
            await _session.AcknowledgeUploadAsync(submission, prepared.OperationId, reference);
            Assert.That(_session.IsDirty, Is.True);
            Assert.That(_session.DurableCheckpoint.IsPending, Is.False);
            await _session.FlushAsync();
            Assert.That(_session.DurableCheckpoint.IsPending, Is.True);
            Assert.That(_session.DurableCheckpoint.PendingUpload, Is.Null);
            Assert.That(_session.DurableCheckpoint.CloudSnapshotId, Is.EqualTo(prepared.SnapshotId));
            Assert.That(_session.Read(_inventory).Coins, Is.EqualTo(99));
        }

        [Test]
        public async Task BeginUploadSubmissionAsync_WhenOwnerClosesDuringCommit_RevokesSendAndRejectsQueuedWork()
        {
            _session = CloudSession();
            await _session.OpenAsync(true);
            PlayerProgressPendingUpload prepared = await _session.PrepareUploadAsync(_session.DurableCheckpoint,
                Guid.NewGuid().ToString("N"), Guid.NewGuid().ToString("N"), Encoding.UTF8.GetBytes("old-envelope"));
            _storage.WriteGate = NewGate();
            Task<PlayerProgressUploadSubmission> marking = _session.BeginUploadSubmissionAsync(prepared);
            Task<PlayerProgressUploadSubmission> queued = _session.BeginUploadSubmissionAsync(prepared);
            Task closing = _session.CloseAsync();
            _storage.WriteGate.SetResult(true);
            PlayerProgressUploadSubmission submission = await marking;
            await ExpectFailure<ObjectDisposedException>(queued);
            await closing;
            Assert.That(submission.TryAcquireSend(out _), Is.False);
            Assert.That(_session.DurableCheckpoint.PendingUpload.State,
                Is.EqualTo(PlayerProgressUploadState.MayHaveSubmitted));
        }

        [Test]
        public async Task PrepareUploadAsync_WhenQueued_FreezesInputBeforeAwaitingOwnerGate()
        {
            _session = CloudSession();
            await _session.OpenAsync(true);
            PlayerProgressCheckpoint captured = _session.DurableCheckpoint;
            _storage.WriteGate = NewGate();
            Task commit = _session.CommitAsync(CoinsDraft(3), true);
            byte[] bytes = Encoding.UTF8.GetBytes("frozen");
            Task<PlayerProgressPendingUpload> preparing = _session.PrepareUploadAsync(captured,
                Guid.NewGuid().ToString("N"), Guid.NewGuid().ToString("N"), bytes);
            bytes[0] = 0;
            _storage.WriteGate.SetResult(true);
            await commit;
            PlayerProgressPendingUpload prepared = await preparing;
            Assert.That(prepared.CopyEnvelope(), Is.EqualTo(Encoding.UTF8.GetBytes("frozen")));
            Assert.That(_session.Read(_inventory).Coins, Is.EqualTo(3));
        }

        private PlayerProgressSession CloudSession()
        {
            return new PlayerProgressSession(Registry(), _save,
                new PlayerProgressProfile("test", "ugs", "player", PlayerProgressProfileKind.Player));
        }

        private PlayerProgressSnapshot Replacement(int coins, int keys, int chapter,
            PlayerProgressSection opaque = null)
        {
            List<PlayerProgressSection> sections = new List<PlayerProgressSection>
            {
                Encode(_inventory.Id, new InventoryData { Coins = coins, Keys = keys }),
                Encode(_map.Id, new MapProgressData { Chapter = chapter })
            };
            if (opaque != null)
            {
                sections.Add(opaque);
            }
            return new PlayerProgressSnapshot(Guid.NewGuid().ToString("N"), sections);
        }

        private PlayerProgressDataDefinition<InventoryData> InventoryDefinition()
        {
            return new PlayerProgressDataDefinition<InventoryData>("test.inventory", 1,
                () => new InventoryData(),
                data => data.Coins < 0 || data.Keys < 0 || data.Items == null ? "Invalid inventory." : null);
        }

        private PlayerProgressRegistry Registry()
        {
            PlayerProgressRegistry registry = null;
            registry = new PlayerProgressRegistry(_serializer, 8192, snapshot =>
            {
                InventoryData inventory = registry.Read(snapshot, _inventory);
                MapProgressData map = registry.Read(snapshot, _map);
                return (long)map.Chapter > (long)inventory.Keys + 1
                    ? "More keys are required for this chapter." : null;
            });
            registry.Register(_inventory);
            registry.Register(_map);
            return registry;
        }

        private PlayerProgressSession Session(PlayerProgressRegistry registry = null, string subject = "player")
        {
            return new PlayerProgressSession(registry ?? _registry, _save, Profile(subject));
        }

        private static PlayerProgressProfile Profile(string subject = "player")
        {
            return new PlayerProgressProfile("test", "local", subject, PlayerProgressProfileKind.Guest);
        }

        private PlayerProgressDraft CoinsDraft(int coins)
        {
            PlayerProgressDraft draft = _session.BeginEdit();
            InventoryData data = draft.Read(_inventory);
            data.Coins = coins;
            draft.Set(_inventory, data);
            return draft;
        }

        private PlayerProgressSection Encode<TData>(string id, TData data)
        {
            return new PlayerProgressSection(id, 1, _serializer.Serialize(data));
        }

        private async Task SeedAsync(IEnumerable<PlayerProgressSection> sections)
        {
            PlayerProgressLocalSession journal = new PlayerProgressLocalSession(_save, Profile(), 8192);
            await journal.OpenAsync();
            await journal.CheckpointAsync(new PlayerProgressSnapshot(Guid.NewGuid().ToString("N"), sections));
            await journal.CloseAsync();
        }

        private static PlayerProgressSection Find(PlayerProgressSnapshot snapshot, string id)
        {
            foreach (PlayerProgressSection section in snapshot.Sections)
            {
                if (section.Id == id)
                {
                    return section;
                }
            }
            throw new InvalidOperationException("Missing test section.");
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

        [Serializable]
        private sealed class InventoryData
        {
            public int Coins;
            public int Keys;
            public int[] Items = Array.Empty<int>();
        }

        [Serializable]
        private sealed class MapProgressData
        {
            public int Chapter;
        }

        [Serializable]
        private sealed class CollectionData
        {
            public Dictionary<string, int[]> Owned = new Dictionary<string, int[]>();
        }

        private sealed class JsonSerializer : ISaveSerializer
        {
            internal int Serializations;
            internal int Deserializations;

            public byte[] Serialize<TValue>(TValue value)
            {
                Serializations++;
                return Encoding.UTF8.GetBytes(JsonConvert.SerializeObject(value));
            }

            public TValue Deserialize<TValue>(byte[] data)
            {
                Deserializations++;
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
            internal readonly Dictionary<string, byte[]> Values = new Dictionary<string, byte[]>();
            internal TaskCompletionSource<bool> WriteGate;
            internal TaskCompletionSource<bool> ReadGate;
            internal bool FailWrite;
            internal int Writes;

            public async Task WriteAsync(string key, byte[] data, CancellationToken cancellationToken = default)
            {
                if (WriteGate != null)
                {
                    await WriteGate.Task;
                }
                if (FailWrite)
                {
                    throw new InvalidOperationException("Injected pre-commit write failure.");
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
                return Values.TryGetValue(key, out byte[] data) ? data : null;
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
