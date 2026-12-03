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
    public sealed partial class PlayerProgressSessionTests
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
    }
}
