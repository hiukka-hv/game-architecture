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
    public sealed partial class PlayerProgressSessionTests
    {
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
    }
}
