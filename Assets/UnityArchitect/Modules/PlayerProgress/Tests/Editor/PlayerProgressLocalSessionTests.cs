using System;
using System.Collections.Generic;
using System.Security.Cryptography;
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
        public async Task CancelPreparedUploadAsync_WhenPersistenceFails_RetryPreservesNewerData()
        {
            PlayerProgressLocalSession session = await OpenAsync();
            await session.CheckpointAsync(Snapshot(1));
            PlayerProgressPendingUpload prepared = await PrepareAsync(session);
            _storage.FailWrite = true;
            await ExpectFailure<InvalidOperationException>(session.CancelPreparedUploadAsync(prepared));
            Assert.That(session.Current.PendingUpload, Is.SameAs(prepared));
            _storage.FailWrite = false;
            PlayerProgressCheckpoint newer = await session.CheckpointAsync(Snapshot(2));
            await session.CancelPreparedUploadAsync(prepared);
            Assert.That(session.Current.Snapshot, Is.SameAs(newer.Snapshot));
            Assert.That(session.Current.Revision, Is.EqualTo(newer.Revision));
            Assert.That(session.Current.AcknowledgedRevision, Is.Zero);
            Assert.That(session.Current.PendingUpload, Is.Null);
            await ExpectFailure<InvalidOperationException>(session.BeginUploadSubmissionAsync(prepared));
            await ExpectFailure<InvalidOperationException>(session.CancelPreparedUploadAsync(prepared));
            await session.CloseAsync();
            session = await OpenAsync();
            Assert.That(session.Current.PendingUpload, Is.Null);
            Assert.That(session.Current.Snapshot.Id, Is.EqualTo(newer.Snapshot.Id));
            await session.CloseAsync();
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task CancelPreparedUploadAsync_WhenRacingBegin_OnlyFirstOwnerSucceeds(bool beginFirst)
        {
            PlayerProgressLocalSession session = await OpenAsync();
            await session.CheckpointAsync(Snapshot(1));
            PlayerProgressPendingUpload prepared = await PrepareAsync(session);
            _storage.WriteGate = NewGate();
            Task first = beginFirst ? (Task)session.BeginUploadSubmissionAsync(prepared)
                : session.CancelPreparedUploadAsync(prepared);
            Task second = beginFirst ? session.CancelPreparedUploadAsync(prepared)
                : (Task)session.BeginUploadSubmissionAsync(prepared);
            Assert.That(first.IsCompleted, Is.False);
            Assert.That(second.IsCompleted, Is.False);
            _storage.WriteGate.SetResult(true);
            await first;
            await ExpectFailure<InvalidOperationException>(second);
            if (beginFirst)
            {
                PlayerProgressUploadSubmission submission = await (Task<PlayerProgressUploadSubmission>)first;
                Assert.That(submission.TryAcquireSend(out _), Is.True);
                Assert.That(session.Current.PendingUpload.State, Is.EqualTo(PlayerProgressUploadState.MayHaveSubmitted));
            }
            else
            {
                Assert.That(session.Current.PendingUpload, Is.Null);
            }
            await session.CloseAsync();
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task CancelPreparedUploadAsync_WhenCanceled_RespectsCommitBoundary(bool afterStorageStarts)
        {
            PlayerProgressLocalSession session = await OpenAsync();
            await session.CheckpointAsync(Snapshot(1));
            PlayerProgressPendingUpload prepared = await PrepareAsync(session);
            using (CancellationTokenSource source = new CancellationTokenSource())
            {
                if (afterStorageStarts)
                {
                    _storage.WriteGate = NewGate();
                    Task cancel = session.CancelPreparedUploadAsync(prepared, source.Token);
                    source.Cancel();
                    _storage.WriteGate.SetResult(true);
                    await cancel;
                    Assert.That(session.Current.PendingUpload, Is.Null);
                }
                else
                {
                    source.Cancel();
                    await ExpectFailure<OperationCanceledException>(
                        session.CancelPreparedUploadAsync(prepared, source.Token));
                    Assert.That(session.Current.PendingUpload, Is.SameAs(prepared));
                    await session.CancelPreparedUploadAsync(prepared);
                }
            }
            await session.CloseAsync();
        }

        [TestCase("foreign")]
        [TestCase("restored")]
        [TestCase("closed")]
        public async Task CancelPreparedUploadAsync_WhenOwnershipInvalid_RejectsWithoutWrite(string scenario)
        {
            PlayerProgressLocalSession session = await OpenAsync();
            await session.CheckpointAsync(Snapshot(1));
            PlayerProgressPendingUpload prepared = await PrepareAsync(session);
            await ExpectFailure<ArgumentNullException>(session.CancelPreparedUploadAsync(null));
            if (scenario == "foreign")
            {
                PlayerProgressLocalSession other = await OpenAsync();
                prepared = other.Current.PendingUpload;
                await other.CloseAsync();
            }
            else
            {
                await session.CloseAsync();
                if (scenario == "restored")
                {
                    session = await OpenAsync();
                    prepared = session.Current.PendingUpload;
                }
            }
            int writes = _storage.Writes;
            await ExpectFailure<InvalidOperationException>(session.CancelPreparedUploadAsync(prepared));
            Assert.That(_storage.Writes, Is.EqualTo(writes));
            await session.CloseAsync();
        }

        [Test]
        public async Task ReconcileConditionalUploadAsync_WhenCanceledAfterStorageStarts_PreservesCommittedResult()
        {
            PlayerProgressLocalSession session = await OpenAsync();
            PlayerProgressPendingUpload pending = await PrepareConditionalAsync(session);
            _storage.WriteGate = NewGate();
            using (CancellationTokenSource source = new CancellationTokenSource())
            {
                Task<PlayerProgressCheckpoint> reconciliation =
                    session.ReconcileConditionalUploadAsync(ConditionalProof(pending), source.Token);
                Assert.That(reconciliation.IsCompleted, Is.False);
                source.Cancel();
                _storage.WriteGate.SetResult(true);
                PlayerProgressCheckpoint result = await reconciliation;
                Assert.That(result.PendingUpload, Is.Null);
                Assert.That(result.CloudSnapshotId, Is.EqualTo(pending.SnapshotId));
            }
            await session.CloseAsync();
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task ReconcileConditionalUploadAsync_WhenLiveOrReopened_PreservesNewerCheckpoint(bool reopen)
        {
            PlayerProgressLocalSession session = await OpenAsync();
            PlayerProgressPendingUpload pending = await PrepareConditionalAsync(session);
            PlayerProgressConditionalUpdateProof proof = ConditionalProof(pending);
            PlayerProgressCheckpoint newer = await session.CheckpointAsync(Snapshot(3));
            if (reopen)
            {
                await session.CloseAsync();
                session = await OpenAsync();
                proof = ConditionalProof(session.Current.PendingUpload);
            }
            await session.ReconcileConditionalUploadAsync(proof);
            Assert.That(session.Current.PendingUpload, Is.Null);
            Assert.That(session.Current.Snapshot.Id, Is.EqualTo(newer.Snapshot.Id));
            Assert.That(session.Current.Revision, Is.EqualTo(newer.Revision));
            Assert.That(session.Current.AcknowledgedRevision, Is.EqualTo(pending.Revision));
            Assert.That(session.Current.CloudSnapshotId, Is.EqualTo(pending.SnapshotId));
            Assert.That(session.Current.CloudReference.WriteLock, Is.EqualTo(proof.ObservedReference.WriteLock));
            Assert.That(session.Current.IsPending, Is.True);
            await session.CloseAsync();
            session = await OpenAsync();
            Assert.That(session.Current.PendingUpload, Is.Null);
            Assert.That(session.Current.Snapshot.Id, Is.EqualTo(newer.Snapshot.Id));
            await session.CloseAsync();
        }

        [Test]
        public async Task ReconcileConditionalUploadAsync_WhenPersistenceFails_RetryDoesNotDiscardNewerData()
        {
            PlayerProgressLocalSession session = await OpenAsync();
            PlayerProgressPendingUpload pending = await PrepareConditionalAsync(session);
            PlayerProgressConditionalUpdateProof proof = ConditionalProof(pending);
            PlayerProgressCheckpoint before = session.Current;
            _storage.FailWrite = true;
            await ExpectFailure<InvalidOperationException>(session.ReconcileConditionalUploadAsync(proof));
            Assert.That(session.Current, Is.SameAs(before));
            _storage.FailWrite = false;
            await session.CheckpointAsync(Snapshot(3));
            await session.ReconcileConditionalUploadAsync(proof);
            Assert.That(session.Current.Snapshot.Sections[0].CopyPayload(), Is.EqualTo(new byte[] { 3 }));
            Assert.That(session.Current.PendingUpload, Is.Null);
            await session.CloseAsync();
        }

        [TestCase("operation")]
        [TestCase("hash")]
        [TestCase("base")]
        [TestCase("profile")]
        public async Task ReconcileConditionalUploadAsync_WhenProofMismatches_RejectsBeforeWrite(string mismatch)
        {
            PlayerProgressLocalSession session = await OpenAsync();
            PlayerProgressPendingUpload pending = await PrepareConditionalAsync(session);
            PlayerProgressCloudReference expected = pending.ExpectedReference;
            PlayerProgressCloudReference observed = Reference(pending, "next-lock");
            string operation = pending.OperationId;
            if (mismatch == "operation")
            {
                operation = Guid.NewGuid().ToString("N");
            }
            else if (mismatch == "hash")
            {
                observed = new PlayerProgressCloudReference(observed.ProfileKey, observed.CandidateId,
                    observed.SnapshotId, new string('f', 64), observed.WriteLock);
            }
            else if (mismatch == "base")
            {
                expected = new PlayerProgressCloudReference(expected.ProfileKey, expected.CandidateId,
                    expected.SnapshotId, expected.ContentHash, "wrong-base");
            }
            else
            {
                expected = new PlayerProgressCloudReference(Profile("other").StorageKey, expected.CandidateId,
                    expected.SnapshotId, expected.ContentHash, expected.WriteLock);
                observed = new PlayerProgressCloudReference(expected.ProfileKey, observed.CandidateId,
                    observed.SnapshotId, observed.ContentHash, observed.WriteLock);
            }
            int writes = _storage.Writes;
            await ExpectFailure<InvalidOperationException>(session.ReconcileConditionalUploadAsync(
                new PlayerProgressConditionalUpdateProof(operation, expected, observed)));
            Assert.That(_storage.Writes, Is.EqualTo(writes));
            Assert.That(session.Current.PendingUpload, Is.SameAs(pending));
            await session.CloseAsync();
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task ReconcileConditionalUploadAsync_WhenCreateOrOnlyPrepared_RejectsProof(bool preparedOnly)
        {
            PlayerProgressLocalSession session = await OpenAsync();
            PlayerProgressPendingUpload pending;
            PlayerProgressCloudReference expected;
            if (preparedOnly)
            {
                pending = await PrepareConditionalAsync(session, false);
                expected = pending.ExpectedReference;
            }
            else
            {
                await session.CheckpointAsync(Snapshot(1));
                pending = await PrepareAsync(session);
                await session.BeginUploadSubmissionAsync(pending);
                pending = session.Current.PendingUpload;
                expected = new PlayerProgressCloudReference(pending.ProfileKey, pending.CandidateId,
                    Guid.NewGuid().ToString("N"), new string('a', 64), "old-lock");
            }
            int writes = _storage.Writes;
            await ExpectFailure<InvalidOperationException>(session.ReconcileConditionalUploadAsync(
                new PlayerProgressConditionalUpdateProof(pending.OperationId, expected, Reference(pending, "new-lock"))));
            Assert.That(_storage.Writes, Is.EqualTo(writes));
            Assert.That(session.Current.PendingUpload, Is.SameAs(pending));
            await session.CloseAsync();
        }

        [Test]
        public async Task ReconcileConditionalUploadAsync_WhenCanceledNullRepeatedOrClosed_RejectsMutation()
        {
            PlayerProgressLocalSession session = await OpenAsync();
            PlayerProgressPendingUpload pending = await PrepareConditionalAsync(session);
            PlayerProgressConditionalUpdateProof proof = ConditionalProof(pending);
            int writes = _storage.Writes;
            await ExpectFailure<ArgumentNullException>(session.ReconcileConditionalUploadAsync(null));
            using (CancellationTokenSource source = new CancellationTokenSource())
            {
                source.Cancel();
                await ExpectFailure<OperationCanceledException>(session.ReconcileConditionalUploadAsync(proof, source.Token));
            }
            Assert.That(_storage.Writes, Is.EqualTo(writes));
            await session.ReconcileConditionalUploadAsync(proof);
            writes = _storage.Writes;
            await ExpectFailure<InvalidOperationException>(session.ReconcileConditionalUploadAsync(proof));
            await session.CloseAsync();
            await ExpectFailure<InvalidOperationException>(session.ReconcileConditionalUploadAsync(proof));
            Assert.That(_storage.Writes, Is.EqualTo(writes));
        }

        [TestCase("lock")]
        [TestCase("snapshot")]
        [TestCase("candidate")]
        [TestCase("operation")]
        [TestCase("null")]
        public async Task ConditionalUpdateProof_WhenInvalid_RejectsStructure(string invalid)
        {
            PlayerProgressLocalSession session = await OpenAsync();
            PlayerProgressPendingUpload pending = await PrepareConditionalAsync(session);
            PlayerProgressCloudReference baseline = pending.ExpectedReference;
            PlayerProgressCloudReference observed = new PlayerProgressCloudReference(baseline.ProfileKey,
                invalid == "candidate" ? Guid.NewGuid().ToString("N") : baseline.CandidateId,
                invalid == "snapshot" ? baseline.SnapshotId : pending.SnapshotId, pending.ContentHash,
                invalid == "lock" ? baseline.WriteLock : "new-lock");
            Assert.That(() => new PlayerProgressConditionalUpdateProof(
                invalid == "operation" ? "invalid" : pending.OperationId,
                invalid == "null" ? null : baseline, observed), Throws.InstanceOf<ArgumentException>());
            await session.CloseAsync();
        }

        private async Task<PlayerProgressPendingUpload> PrepareConditionalAsync(
            PlayerProgressLocalSession session, bool submit = true)
        {
            await session.CheckpointAsync(Snapshot(1));
            PlayerProgressPendingUpload first = await PrepareAsync(session);
            PlayerProgressUploadSubmission sent = await session.BeginUploadSubmissionAsync(first);
            sent.TryAcquireSend(out _);
            PlayerProgressCloudReference baseline = Reference(first);
            await session.AcknowledgeUploadAsync(sent, first.OperationId, baseline);
            await session.CheckpointAsync(Snapshot(2));
            PlayerProgressPendingUpload prepared = await session.PrepareUploadAsync(session.Current,
                first.CandidateId, Guid.NewGuid().ToString("N"), Encoding.UTF8.GetBytes("update"), baseline);
            if (submit)
            {
                PlayerProgressUploadSubmission update = await session.BeginUploadSubmissionAsync(prepared);
                update.TryAcquireSend(out _);
            }
            return session.Current.PendingUpload;
        }

        private static PlayerProgressConditionalUpdateProof ConditionalProof(PlayerProgressPendingUpload pending)
        {
            return new PlayerProgressConditionalUpdateProof(
                pending.OperationId, pending.ExpectedReference, Reference(pending, "next-lock"));
        }

        [Test]
        public async Task TryCancelUnsubmittedUploadAsync_WhenUnacquired_PreservesNewerCheckpointAndBaseline()
        {
            PlayerProgressLocalSession session = await OpenAsync();
            await session.CheckpointAsync(Snapshot(1));
            PlayerProgressPendingUpload first = await PrepareAsync(session);
            PlayerProgressUploadSubmission sent = await session.BeginUploadSubmissionAsync(first);
            sent.TryAcquireSend(out _);
            PlayerProgressCloudReference baseline = Reference(first);
            await session.AcknowledgeUploadAsync(sent, first.OperationId, baseline);
            await session.CheckpointAsync(Snapshot(2));
            PlayerProgressPendingUpload prepared = await session.PrepareUploadAsync(session.Current,
                first.CandidateId, Guid.NewGuid().ToString("N"), Encoding.UTF8.GetBytes("next-envelope"), baseline);
            PlayerProgressUploadSubmission submission = await session.BeginUploadSubmissionAsync(prepared);
            PlayerProgressCheckpoint newer = await session.CheckpointAsync(Snapshot(3));
            Assert.That(await session.TryCancelUnsubmittedUploadAsync(submission), Is.True);
            Assert.That(submission.TryAcquireSend(out _), Is.False);
            Assert.That(session.Current.PendingUpload, Is.Null);
            Assert.That(session.Current.Snapshot, Is.SameAs(newer.Snapshot));
            Assert.That(session.Current.Revision, Is.EqualTo(newer.Revision));
            Assert.That(session.Current.AcknowledgedRevision, Is.EqualTo(newer.AcknowledgedRevision));
            Assert.That(session.Current.CloudReference, Is.SameAs(baseline));
            await session.CloseAsync();
            PlayerProgressLocalSession reopened = await OpenAsync();
            Assert.That(reopened.Current.PendingUpload, Is.Null);
            Assert.That(reopened.Current.Snapshot.Id, Is.EqualTo(newer.Snapshot.Id));
            Assert.That(reopened.Current.CloudReference.WriteLock, Is.EqualTo(baseline.WriteLock));
            await reopened.CloseAsync();
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task TryCancelUnsubmittedUploadAsync_WhenSendAcquired_DoesNotWriteOrClearPending(bool observed)
        {
            PlayerProgressLocalSession session = await OpenAsync();
            await session.CheckpointAsync(Snapshot(1));
            PlayerProgressUploadSubmission submission = await session.BeginUploadSubmissionAsync(await PrepareAsync(session));
            Assert.That(submission.TryAcquireSend(out _), Is.True);
            if (observed)
            {
                await session.ObserveUploadAsync(submission.Upload.OperationId, Reference(submission.Upload));
            }
            PlayerProgressCheckpoint before = session.Current;
            int writes = _storage.Writes;
            Assert.That(await session.TryCancelUnsubmittedUploadAsync(submission), Is.False);
            Assert.That(session.Current, Is.SameAs(before));
            Assert.That(_storage.Writes, Is.EqualTo(writes));
            await session.CloseAsync();
        }

        [Test]
        public async Task TryCancelUnsubmittedUploadAsync_WhenPersistenceFails_RevokesSendAndAllowsLocalRetry()
        {
            PlayerProgressLocalSession session = await OpenAsync();
            await session.CheckpointAsync(Snapshot(1));
            PlayerProgressUploadSubmission submission = await session.BeginUploadSubmissionAsync(await PrepareAsync(session));
            PlayerProgressCheckpoint before = session.Current;
            _storage.FailWrite = true;
            await ExpectFailure<InvalidOperationException>(session.TryCancelUnsubmittedUploadAsync(submission));
            Assert.That(session.Current, Is.SameAs(before));
            Assert.That(submission.TryAcquireSend(out _), Is.False);
            _storage.FailWrite = false;
            PlayerProgressCheckpoint newer = await session.CheckpointAsync(Snapshot(2));
            Assert.That(await session.TryCancelUnsubmittedUploadAsync(submission), Is.True);
            Assert.That(session.Current.PendingUpload, Is.Null);
            Assert.That(session.Current.Snapshot.Id, Is.EqualTo(newer.Snapshot.Id));
            await session.CloseAsync();
        }

        [Test]
        public async Task TryCancelUnsubmittedUploadAsync_WhenCanceledBeforeEntry_DoesNotRevokeOrWrite()
        {
            PlayerProgressLocalSession session = await OpenAsync();
            await session.CheckpointAsync(Snapshot(1));
            PlayerProgressUploadSubmission submission = await session.BeginUploadSubmissionAsync(await PrepareAsync(session));
            int writes = _storage.Writes;
            using (CancellationTokenSource source = new CancellationTokenSource())
            {
                source.Cancel();
                await ExpectFailure<OperationCanceledException>(
                    session.TryCancelUnsubmittedUploadAsync(submission, source.Token));
            }
            Assert.That(_storage.Writes, Is.EqualTo(writes));
            Assert.That(submission.TryAcquireSend(out _), Is.True);
            await session.CloseAsync();
        }

        [Test]
        public async Task TryCancelUnsubmittedUploadAsync_WhenCanceledAfterStorageStarts_RetainsCommittedCleanup()
        {
            PlayerProgressLocalSession session = await OpenAsync();
            await session.CheckpointAsync(Snapshot(1));
            PlayerProgressUploadSubmission submission = await session.BeginUploadSubmissionAsync(await PrepareAsync(session));
            _storage.WriteGate = NewGate();
            using (CancellationTokenSource source = new CancellationTokenSource())
            {
                Task<bool> cleanup = session.TryCancelUnsubmittedUploadAsync(submission, source.Token);
                Assert.That(cleanup.IsCompleted, Is.False);
                Assert.That(submission.TryAcquireSend(out _), Is.False);
                source.Cancel();
                _storage.WriteGate.SetResult(true);
                Assert.That(await cleanup, Is.True);
            }
            Assert.That(session.Current.PendingUpload, Is.Null);
            await session.CloseAsync();
        }

        [Test]
        public async Task TryCancelUnsubmittedUploadAsync_WhenForeignOrRestored_RejectsWithoutGrantingSend()
        {
            PlayerProgressLocalSession session = await OpenAsync();
            await session.CheckpointAsync(Snapshot(1));
            PlayerProgressUploadSubmission submission = await session.BeginUploadSubmissionAsync(await PrepareAsync(session));
            PlayerProgressLocalSession other = Session(Profile("other"));
            await other.OpenAsync();
            await ExpectFailure<InvalidOperationException>(other.TryCancelUnsubmittedUploadAsync(submission));
            await other.CloseAsync();
            await session.CloseAsync();
            PlayerProgressLocalSession reopened = await OpenAsync();
            int writes = _storage.Writes;
            await ExpectFailure<InvalidOperationException>(reopened.TryCancelUnsubmittedUploadAsync(submission));
            Assert.That(reopened.Current.PendingUpload, Is.Not.Null);
            Assert.That(_storage.Writes, Is.EqualTo(writes));
            Assert.That(submission.TryAcquireSend(out _), Is.False);
            await reopened.CloseAsync();
        }

        [Test]
        public async Task TryCancelUnsubmittedUploadAsync_WhenNullRepeatedOrClosed_RejectsInvalidOwnership()
        {
            PlayerProgressLocalSession session = await OpenAsync();
            await session.CheckpointAsync(Snapshot(1));
            PlayerProgressUploadSubmission submission = await session.BeginUploadSubmissionAsync(await PrepareAsync(session));
            await ExpectFailure<ArgumentNullException>(session.TryCancelUnsubmittedUploadAsync(null));
            Assert.That(await session.TryCancelUnsubmittedUploadAsync(submission), Is.True);
            int writes = _storage.Writes;
            await ExpectFailure<InvalidOperationException>(session.TryCancelUnsubmittedUploadAsync(submission));
            await session.CloseAsync();
            await ExpectFailure<InvalidOperationException>(session.TryCancelUnsubmittedUploadAsync(submission));
            Assert.That(_storage.Writes, Is.EqualTo(writes));
        }

        [Test]
        public async Task TryCancelUnsubmittedUploadAsync_WhenSendRacesRevocation_OnlyOneWins()
        {
            for (int attempt = 0; attempt < 16; attempt++)
            {
                PlayerProgressLocalSession session = Session(Profile("race-" + attempt));
                await session.OpenAsync();
                await session.CheckpointAsync(Snapshot(1));
                PlayerProgressUploadSubmission submission = await session.BeginUploadSubmissionAsync(await PrepareAsync(session));
                TaskCompletionSource<bool> start = NewGate();
                Task<bool> send = Task.Run(async () =>
                {
                    await start.Task;
                    return submission.TryAcquireSend(out _);
                });
                Task<bool> cancel = Task.Run(async () =>
                {
                    await start.Task;
                    return await session.TryCancelUnsubmittedUploadAsync(submission);
                });
                start.SetResult(true);
                bool[] results = await Task.WhenAll(send, cancel);
                Assert.That(results[0], Is.Not.EqualTo(results[1]));
                Assert.That(session.Current.PendingUpload == null, Is.EqualTo(results[1]));
                Assert.That(submission.TryAcquireSend(out _), Is.False);
                await session.CloseAsync();
            }
        }

        [TestCase(131073)]
        [TestCase(3 * 1024 * 1024)]
        public async Task PrepareUpload_WhenExplicitCapacityExceedsLegacyLimit_ReopensExactFrozenBytes(int size)
        {
            PlayerProgressProfile profile = Profile("large");
            byte[] envelope = Encoding.UTF8.GetBytes(new string('x', size));
            PlayerProgressLocalSession session = new PlayerProgressLocalSession(_save, profile, 64, size);
            await session.OpenAsync();
            PlayerProgressCheckpoint checkpoint = await session.CheckpointAsync(Snapshot(7));
            PlayerProgressPendingUpload upload = await session.PrepareUploadAsync(checkpoint,
                Guid.NewGuid().ToString("N"), Guid.NewGuid().ToString("N"), envelope);
            await session.BeginUploadSubmissionAsync(upload);
            byte[] journal = (byte[])_storage.Values[profile.StorageKey].Clone();
            await session.CloseAsync();
            PlayerProgressLocalSession reduced = new PlayerProgressLocalSession(_save, profile, 64, size - 1);
            Assert.ThrowsAsync<PlayerProgressCapacityExceededException>(async () => await reduced.OpenAsync());
            Assert.That(reduced.Current, Is.Null);
            Assert.That(_storage.Values[profile.StorageKey], Is.EqualTo(journal));
            await reduced.CloseAsync();
            session = new PlayerProgressLocalSession(_save, profile, 64, size);
            Assert.That(await session.OpenAsync(), Is.EqualTo(VersionedSaveLoadStatus.Succeeded));
            Assert.That(session.Current.PendingUpload.CopyEnvelope(), Is.EqualTo(envelope));
            Assert.That(session.Current.PendingUpload.ContentHash, Is.EqualTo(upload.ContentHash));
            Assert.That(session.Current.PendingUpload.State, Is.EqualTo(PlayerProgressUploadState.MayHaveSubmitted));
            Assert.That(session.Current.Snapshot.Sections[0].CopyPayload(), Is.EqualTo(new byte[] { 7 }));
            await session.CloseAsync();
        }

        [Test]
        public async Task PrepareUpload_WhenOverConfiguredBudget_DoesNotStageOrModifyCheckpoint()
        {
            PlayerProgressLocalSession session = new PlayerProgressLocalSession(_save, Profile("a"), 64, 100);
            await session.OpenAsync();
            PlayerProgressCheckpoint checkpoint = await session.CheckpointAsync(Snapshot(7));
            byte[] journal = (byte[])_storage.Values[session.Profile.StorageKey].Clone();
            Assert.ThrowsAsync<PlayerProgressCapacityExceededException>(async () => await session.PrepareUploadAsync(
                checkpoint, Guid.NewGuid().ToString("N"), Guid.NewGuid().ToString("N"), new byte[101]));
            Assert.That(session.Current, Is.SameAs(checkpoint));
            Assert.That(session.Current.PendingUpload, Is.Null);
            Assert.That(_storage.Values[session.Profile.StorageKey], Is.EqualTo(journal));
            await session.CloseAsync();
        }

        [Test]
        public async Task Open_WhenPayloadBudgetReduced_PreservesJournalAndReportsCapacity()
        {
            PlayerProgressLocalSession session = new PlayerProgressLocalSession(_save, Profile("a"), 64);
            await session.OpenAsync();
            await session.CheckpointAsync(new PlayerProgressSnapshot(Guid.NewGuid().ToString("N"),
                new[] { new PlayerProgressSection("data", 1, new byte[64]) }));
            byte[] journal = (byte[])_storage.Values[session.Profile.StorageKey].Clone();
            await session.CloseAsync();
            session = new PlayerProgressLocalSession(_save, Profile("a"), 63);
            PlayerProgressCapacityExceededException error = Assert.ThrowsAsync<PlayerProgressCapacityExceededException>(
                async () => await session.OpenAsync());
            Assert.That(error.Kind, Is.EqualTo(PlayerProgressCapacityKind.LocalPayload));
            Assert.That(_storage.Values[session.Profile.StorageKey], Is.EqualTo(journal));
            await session.CloseAsync();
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

        [TestCase(false)]
        [TestCase(true)]
        public async Task OpenAsync_WhenSchemaOneFixtureExists_PreservesBytesAndDoesNotInventCandidate(bool acknowledged)
        {
            string snapshotId = Guid.NewGuid().ToString("N");
            JObject legacy = new JObject
            {
                ["ProtocolVersion"] = 1,
                ["ProfileKey"] = Profile("a").StorageKey,
                ["Revision"] = 7,
                ["AcknowledgedRevision"] = acknowledged ? 7 : 0,
                ["CloudRevision"] = acknowledged ? "legacy-lock" : null,
                ["CloudSnapshotId"] = acknowledged ? snapshotId : null,
                ["SnapshotId"] = snapshotId,
                ["Sections"] = new JArray(new JObject
                {
                    ["Id"] = "wallet", ["SchemaVersion"] = 1, ["Payload"] = "Bw=="
                })
            };
            StoreDocument(legacy, 1);
            byte[] original = _storage.Values[Profile("a").StorageKey];
            PlayerProgressLocalSession session = await OpenAsync();
            Assert.That(session.Current.Revision, Is.EqualTo(7));
            Assert.That(session.Current.Snapshot.Sections[0].CopyPayload(), Is.EqualTo(new byte[] { 7 }));
            Assert.That(session.Current.CloudReference, Is.Null);
            Assert.That(session.Current.PendingUpload, Is.Null);
            Assert.That(session.Current.IsCloudBaselineUnresolved, Is.EqualTo(acknowledged));
            Assert.That(_storage.Values[session.Profile.StorageKey], Is.SameAs(original));
            Assert.That(_storage.Writes, Is.Zero);
            await session.CheckpointAsync(Snapshot(8));
            Assert.That(ReadEnvelope()["SchemaVersion"].Value<int>(), Is.EqualTo(2));
            if (acknowledged)
            {
                await ExpectFailure<InvalidOperationException>(PrepareAsync(session));
            }
            await session.CloseAsync();
            PlayerProgressLocalSession reopened = await OpenAsync();
            Assert.That(reopened.Current.Revision, Is.EqualTo(8));
            Assert.That(reopened.Current.CloudRevision, Is.EqualTo(acknowledged ? "legacy-lock" : null));
        }

        [TestCase(PlayerProgressUploadState.Prepared)]
        [TestCase(PlayerProgressUploadState.MayHaveSubmitted)]
        [TestCase(PlayerProgressUploadState.PayloadObserved)]
        public async Task OpenAsync_WhenPendingUploadRestored_PreservesOlderBytesWithoutResendAuthority(
            PlayerProgressUploadState state)
        {
            PlayerProgressLocalSession session = await OpenAsync();
            await session.CheckpointAsync(Snapshot(1));
            byte[] envelope = Encoding.UTF8.GetBytes("{\"revision\":1}");
            PlayerProgressPendingUpload prepared = await PrepareAsync(session, envelope);
            envelope[0] = 0;
            prepared.CopyEnvelope()[0] = 0;
            PlayerProgressUploadSubmission submission = null;
            if (state != PlayerProgressUploadState.Prepared)
            {
                submission = await session.BeginUploadSubmissionAsync(prepared);
                Assert.That(submission.TryAcquireSend(out PlayerProgressPendingUpload sending), Is.True);
                Assert.That(sending.OperationId, Is.EqualTo(prepared.OperationId));
                Assert.That(submission.TryAcquireSend(out _), Is.False);
                if (state == PlayerProgressUploadState.PayloadObserved)
                {
                    await session.ObserveUploadAsync(prepared.OperationId, Reference(prepared));
                }
            }
            await session.CheckpointAsync(Snapshot(2));
            await session.CloseAsync();
            PlayerProgressLocalSession reopened = await OpenAsync();
            PlayerProgressPendingUpload restored = reopened.Current.PendingUpload;
            Assert.That(restored.CopyEnvelope(), Is.EqualTo(Encoding.UTF8.GetBytes("{\"revision\":1}")));
            Assert.That(restored.Revision, Is.EqualTo(1));
            Assert.That(restored.State, Is.EqualTo(state));
            Assert.That(reopened.Current.Snapshot.Sections[0].CopyPayload(), Is.EqualTo(new byte[] { 2 }));
            await ExpectFailure<InvalidOperationException>(reopened.BeginUploadSubmissionAsync(restored));
            await ExpectFailure<InvalidOperationException>(reopened.BeginUploadSubmissionAsync(prepared));
            await ExpectFailure<InvalidOperationException>(reopened.AcknowledgeAsync(reopened.Current, "bypass"));
            await ExpectFailure<InvalidOperationException>(reopened.AcknowledgeUploadAsync(submission,
                prepared.OperationId, Reference(prepared)));
            await ExpectFailure<InvalidOperationException>(PrepareAsync(reopened));
            await reopened.CheckpointAsync(Snapshot(3));
            Assert.That(reopened.Current.PendingUpload.OperationId, Is.EqualTo(prepared.OperationId));
        }

        [Test]
        public async Task BeginUploadSubmissionAsync_WhenMarkerWriteFails_GrantsNoAuthorityAndCanRetryLocally()
        {
            PlayerProgressLocalSession session = await OpenAsync();
            await session.CheckpointAsync(Snapshot(1));
            PlayerProgressPendingUpload prepared = await PrepareAsync(session);
            _storage.FailWrite = true;
            await ExpectFailure<InvalidOperationException>(session.BeginUploadSubmissionAsync(prepared));
            Assert.That(session.Current.PendingUpload, Is.SameAs(prepared));
            _storage.FailWrite = false;
            PlayerProgressUploadSubmission submission = await session.BeginUploadSubmissionAsync(prepared);
            Assert.That(submission.TryAcquireSend(out _), Is.True);
            await ExpectFailure<InvalidOperationException>(session.BeginUploadSubmissionAsync(prepared));
        }

        [Test]
        public async Task PrepareUploadAsync_WhenWriteFails_PreservesCheckpointAndAllowsFreshPreparation()
        {
            PlayerProgressLocalSession session = await OpenAsync();
            PlayerProgressCheckpoint checkpoint = await session.CheckpointAsync(Snapshot(1));
            _storage.FailWrite = true;
            await ExpectFailure<InvalidOperationException>(PrepareAsync(session));
            Assert.That(session.Current, Is.SameAs(checkpoint));
            _storage.FailWrite = false;
            Assert.That((await PrepareAsync(session)).State, Is.EqualTo(PlayerProgressUploadState.Prepared));
        }

        [Test]
        public async Task BeginUploadSubmissionAsync_WhenCloseRacesMarkerCommit_RevokesUnusedCapability()
        {
            PlayerProgressLocalSession session = await OpenAsync();
            await session.CheckpointAsync(Snapshot(1));
            PlayerProgressPendingUpload prepared = await PrepareAsync(session);
            _storage.WriteGate = NewGate();
            Task<PlayerProgressUploadSubmission> marking = session.BeginUploadSubmissionAsync(prepared);
            Task closing = session.CloseAsync();
            _storage.WriteGate.SetResult(true);
            PlayerProgressUploadSubmission submission = await marking;
            await closing;
            Assert.That(submission.TryAcquireSend(out _), Is.False);
            Assert.That(session.Current.PendingUpload.State, Is.EqualTo(PlayerProgressUploadState.MayHaveSubmitted));
            PlayerProgressLocalSession reopened = await OpenAsync();
            await ExpectFailure<InvalidOperationException>(reopened.BeginUploadSubmissionAsync(reopened.Current.PendingUpload));
        }

        [Test]
        public async Task BeginUploadSubmissionAsync_WhenCanceledAfterStorageCommit_PublishesDurableMarker()
        {
            PlayerProgressLocalSession session = await OpenAsync();
            await session.CheckpointAsync(Snapshot(1));
            PlayerProgressPendingUpload prepared = await PrepareAsync(session);
            _storage.WriteGate = NewGate();
            using (CancellationTokenSource source = new CancellationTokenSource())
            {
                Task<PlayerProgressUploadSubmission> marking = session.BeginUploadSubmissionAsync(prepared, source.Token);
                source.Cancel();
                _storage.WriteGate.SetResult(true);
                PlayerProgressUploadSubmission submission = await marking;
                Assert.That(session.Current.PendingUpload.State, Is.EqualTo(PlayerProgressUploadState.MayHaveSubmitted));
                await session.CloseAsync();
                Assert.That(submission.TryAcquireSend(out _), Is.False);
            }
        }

        [Test]
        public async Task AcknowledgeUploadAsync_WhenLocalCommitFails_RetainsExactCompletionAndNewerProgress()
        {
            PlayerProgressLocalSession session = await OpenAsync();
            await session.CheckpointAsync(Snapshot(1));
            PlayerProgressPendingUpload upload = await PrepareAsync(session);
            PlayerProgressUploadSubmission submission = await session.BeginUploadSubmissionAsync(upload);
            PlayerProgressCloudReference confirmed = Reference(upload);
            await ExpectFailure<InvalidOperationException>(session.AcknowledgeUploadAsync(submission,
                upload.OperationId, confirmed));
            Assert.That(submission.TryAcquireSend(out _), Is.True);
            await session.CheckpointAsync(Snapshot(2));
            _storage.FailWrite = true;
            await ExpectFailure<InvalidOperationException>(session.AcknowledgeUploadAsync(submission,
                upload.OperationId, confirmed));
            Assert.That(session.Current.AcknowledgedRevision, Is.Zero);
            Assert.That(session.Current.PendingUpload.OperationId, Is.EqualTo(upload.OperationId));
            Assert.That(submission.TryAcquireSend(out _), Is.False);
            _storage.FailWrite = false;
            await ExpectFailure<InvalidOperationException>(session.AcknowledgeUploadAsync(submission,
                upload.OperationId, Reference(upload, "different-completion")));
            await session.AcknowledgeUploadAsync(submission, upload.OperationId, confirmed);
            Assert.That(session.Current.Revision, Is.EqualTo(2));
            Assert.That(session.Current.AcknowledgedRevision, Is.EqualTo(1));
            Assert.That(session.Current.IsPending, Is.True);
            Assert.That(session.Current.PendingUpload, Is.Null);
            Assert.That(session.Current.CloudReference.WriteLock, Is.EqualTo(confirmed.WriteLock));
            await ExpectFailure<InvalidOperationException>(session.AcknowledgeUploadAsync(submission,
                upload.OperationId, confirmed));
            await ExpectFailure<InvalidOperationException>(session.AcknowledgeAsync(session.Current, "legacy-bypass"));
            await session.CloseAsync();
            PlayerProgressLocalSession reopened = await OpenAsync();
            Assert.That(reopened.Current.CloudReference.SnapshotId, Is.EqualTo(upload.SnapshotId));
            PlayerProgressPendingUpload update = await reopened.PrepareUploadAsync(reopened.Current,
                upload.CandidateId, Guid.NewGuid().ToString("N"), Encoding.UTF8.GetBytes("update"), confirmed);
            Assert.That(update.IsCreate, Is.False);
            PlayerProgressUploadSubmission updating = await reopened.BeginUploadSubmissionAsync(update);
            Assert.That(updating.TryAcquireSend(out _), Is.True);
            await reopened.AcknowledgeUploadAsync(updating, update.OperationId, Reference(update, "lock-2"));
            Assert.That(reopened.Current.IsPending, Is.False);
        }

        [TestCase("operation")]
        [TestCase("profile")]
        [TestCase("candidate")]
        [TestCase("snapshot")]
        [TestCase("hash")]
        public async Task AcknowledgeUploadAsync_WhenCompletionIsForeign_RejectsWithoutMutation(string field)
        {
            PlayerProgressLocalSession session = await OpenAsync();
            await session.CheckpointAsync(Snapshot(1));
            PlayerProgressPendingUpload upload = await PrepareAsync(session);
            PlayerProgressUploadSubmission submission = await session.BeginUploadSubmissionAsync(upload);
            submission.TryAcquireSend(out _);
            PlayerProgressCheckpoint before = session.Current;
            PlayerProgressCloudReference reference = new PlayerProgressCloudReference(
                field == "profile" ? Profile("b").StorageKey : upload.ProfileKey,
                field == "candidate" ? Guid.NewGuid().ToString("N") : upload.CandidateId,
                field == "snapshot" ? Guid.NewGuid().ToString("N") : upload.SnapshotId,
                field == "hash" ? new string('0', 64) : upload.ContentHash, "lock");
            string operation = field == "operation" ? Guid.NewGuid().ToString("N") : upload.OperationId;
            await ExpectFailure<InvalidOperationException>(session.AcknowledgeUploadAsync(submission, operation, reference));
            await ExpectFailure<InvalidOperationException>(session.ObserveUploadAsync(operation, reference));
            Assert.That(session.Current, Is.SameAs(before));
        }

        [Test]
        public async Task ObserveUploadAsync_WhenReadBackMatches_RemainsPendingAndCannotResubmit()
        {
            PlayerProgressLocalSession session = await OpenAsync();
            await session.CheckpointAsync(Snapshot(1));
            PlayerProgressPendingUpload prepared = await PrepareAsync(session);
            await ExpectFailure<InvalidOperationException>(session.ObserveUploadAsync(prepared.OperationId, Reference(prepared)));
            PlayerProgressUploadSubmission submission = await session.BeginUploadSubmissionAsync(prepared);
            submission.TryAcquireSend(out _);
            await session.ObserveUploadAsync(prepared.OperationId, Reference(prepared));
            int writes = _storage.Writes;
            await session.ObserveUploadAsync(prepared.OperationId, Reference(prepared));
            Assert.That(_storage.Writes, Is.EqualTo(writes));
            Assert.That(session.Current.AcknowledgedRevision, Is.Zero);
            Assert.That(session.Current.PendingUpload.State, Is.EqualTo(PlayerProgressUploadState.PayloadObserved));
            Assert.That(submission.TryAcquireSend(out _), Is.False);
            await session.CloseAsync();
            PlayerProgressLocalSession reopened = await OpenAsync();
            await ExpectFailure<InvalidOperationException>(reopened.AcknowledgeUploadAsync(submission,
                prepared.OperationId, Reference(prepared)));
        }

        [TestCase("hash")]
        [TestCase("state")]
        [TestCase("profile")]
        [TestCase("revision")]
        [TestCase("snapshot")]
        [TestCase("oversized")]
        [TestCase("utf8")]
        [TestCase("outer-version")]
        [TestCase("inner-version")]
        [TestCase("multiple-uploads")]
        [TestCase("null-upload")]
        [TestCase("multiple-references")]
        public async Task OpenAsync_WhenPendingDocumentInvalid_RejectsWithoutOverwriting(string field)
        {
            PlayerProgressLocalSession session = await OpenAsync();
            await session.CheckpointAsync(Snapshot(1));
            await PrepareAsync(session);
            await session.CloseAsync();
            JObject document = ReadDocument();
            JObject upload = (JObject)document["PendingUpload"][0];
            if (field == "hash")
            {
                upload["ContentHash"] = new string('0', 64);
            }
            if (field == "state")
            {
                upload["State"] = 999;
            }
            if (field == "profile")
            {
                upload["ProfileKey"] = Profile("other").StorageKey;
            }
            if (field == "revision")
            {
                upload["Revision"] = 2;
            }
            if (field == "snapshot")
            {
                upload["SnapshotId"] = Guid.NewGuid().ToString("N");
            }
            if (field == "oversized")
            {
                upload["Envelope"] = new string('A', 180000);
            }
            if (field == "utf8")
            {
                upload["Envelope"] = "/w==";
            }
            if (field == "inner-version")
            {
                document["ProtocolVersion"] = 1;
            }
            if (field == "multiple-uploads")
            {
                ((JArray)document["PendingUpload"]).Add(upload.DeepClone());
            }
            if (field == "null-upload")
            {
                document["PendingUpload"] = new JArray(JValue.CreateNull());
            }
            if (field == "multiple-references")
            {
                document["CloudReference"] = new JArray(new JObject(), new JObject());
            }
            StoreDocument(document, field == "outer-version" ? 1 : 2);
            byte[] original = _storage.Values[session.Profile.StorageKey];
            PlayerProgressLocalSession reopened = Session();
            if (field == "oversized")
            {
                await ExpectFailure<PlayerProgressCapacityExceededException>(reopened.OpenAsync());
            }
            else
            {
                Assert.That(await reopened.OpenAsync(), Is.EqualTo(VersionedSaveLoadStatus.Corrupted));
            }
            await ExpectFailure<InvalidOperationException>(reopened.CheckpointAsync(Snapshot(9)));
            Assert.That(_storage.Values[session.Profile.StorageKey], Is.SameAs(original));
        }

        [TestCase(PlayerProgressProfileKind.Guest)]
        [TestCase(PlayerProgressProfileKind.QaCopy)]
        public async Task PrepareUploadAsync_WhenProfileIsNotPlayer_RejectsCloudAuthority(PlayerProgressProfileKind kind)
        {
            PlayerProgressLocalSession session = Session(Profile("a", kind: kind));
            await session.OpenAsync();
            await session.CheckpointAsync(Snapshot(1));
            await ExpectFailure<InvalidOperationException>(PrepareAsync(session));
            Assert.That(session.Current.PendingUpload, Is.Null);
        }

        [Test]
        public async Task PrepareUploadAsync_WhenInputInvalid_RejectsBeforeWriting()
        {
            PlayerProgressLocalSession session = await OpenAsync();
            await session.CheckpointAsync(Snapshot(1));
            int writes = _storage.Writes;
            await ExpectFailure<ArgumentException>(PrepareAsync(session, new byte[0]));
            await ExpectFailure<ArgumentException>(PrepareAsync(session, new byte[131073]));
            await ExpectFailure<ArgumentException>(PrepareAsync(session, new byte[] { 255 }));
            Assert.That(_storage.Writes, Is.EqualTo(writes));
            PlayerProgressLocalSession other = Session(Profile("b"));
            await other.OpenAsync();
            await other.CheckpointAsync(Snapshot(2));
            writes = _storage.Writes;
            await ExpectFailure<ArgumentException>(session.PrepareUploadAsync(other.Current,
                Guid.NewGuid().ToString("N"), Guid.NewGuid().ToString("N"), Encoding.UTF8.GetBytes("data")));
            Assert.That(_storage.Writes, Is.EqualTo(writes));
            Assert.That(session.Current.PendingUpload, Is.Null);
        }

        [Test]
        public async Task PrepareUploadAsync_WhenCanceledWhileQueued_DoesNotReplacePendingOrWrite()
        {
            PlayerProgressLocalSession session = await OpenAsync();
            PlayerProgressCheckpoint captured = await session.CheckpointAsync(Snapshot(1));
            _storage.WriteGate = NewGate();
            Task saving = session.CheckpointAsync(Snapshot(2));
            using (CancellationTokenSource source = new CancellationTokenSource())
            {
                Task pending = session.PrepareUploadAsync(captured, Guid.NewGuid().ToString("N"),
                    Guid.NewGuid().ToString("N"), Encoding.UTF8.GetBytes("old"), cancellationToken: source.Token);
                source.Cancel();
                await ExpectFailure<OperationCanceledException>(pending);
            }
            _storage.WriteGate.SetResult(true);
            await saving;
            Assert.That(session.Current.PendingUpload, Is.Null);
            Assert.That(_storage.Writes, Is.EqualTo(2));
        }

        [Test]
        public async Task ObserveUploadAsync_WhenPersistenceFails_KeepsSubmissionUnresolved()
        {
            PlayerProgressLocalSession session = await OpenAsync();
            await session.CheckpointAsync(Snapshot(1));
            PlayerProgressPendingUpload upload = await PrepareAsync(session);
            PlayerProgressUploadSubmission submission = await session.BeginUploadSubmissionAsync(upload);
            submission.TryAcquireSend(out _);
            _storage.FailWrite = true;
            await ExpectFailure<InvalidOperationException>(session.ObserveUploadAsync(upload.OperationId, Reference(upload)));
            Assert.That(session.Current.PendingUpload.State, Is.EqualTo(PlayerProgressUploadState.MayHaveSubmitted));
            Assert.That(session.Current.AcknowledgedRevision, Is.Zero);
            _storage.FailWrite = false;
            await session.CloseAsync();
            PlayerProgressLocalSession reopened = await OpenAsync();
            await reopened.ObserveUploadAsync(upload.OperationId, Reference(upload));
            Assert.That(reopened.Current.PendingUpload.State, Is.EqualTo(PlayerProgressUploadState.PayloadObserved));
            await ExpectFailure<InvalidOperationException>(reopened.AcknowledgeUploadAsync(submission,
                upload.OperationId, Reference(upload)));
        }

        [Test]
        public async Task PrepareUploadAsync_WhenUpdateReferenceIsStale_RejectsAndPreservesEstablishedBaseline()
        {
            PlayerProgressLocalSession session = await OpenAsync();
            await session.CheckpointAsync(Snapshot(1));
            PlayerProgressPendingUpload first = await PrepareAsync(session);
            PlayerProgressUploadSubmission submission = await session.BeginUploadSubmissionAsync(first);
            submission.TryAcquireSend(out _);
            await session.AcknowledgeUploadAsync(submission, first.OperationId, Reference(first));
            await session.CheckpointAsync(Snapshot(2));
            PlayerProgressCheckpoint current = session.Current;
            await ExpectFailure<InvalidOperationException>(PrepareAsync(session));
            await ExpectFailure<InvalidOperationException>(session.PrepareUploadAsync(current, first.CandidateId,
                Guid.NewGuid().ToString("N"), Encoding.UTF8.GetBytes("new"), Reference(first, "stale-lock")));
            Assert.That(session.Current, Is.SameAs(current));
            PlayerProgressPendingUpload update = await session.PrepareUploadAsync(current, first.CandidateId,
                Guid.NewGuid().ToString("N"), Encoding.UTF8.GetBytes("new"), Reference(first));
            await session.BeginUploadSubmissionAsync(update);
            await session.CloseAsync();
            PlayerProgressLocalSession reopened = await OpenAsync();
            Assert.That(reopened.Current.PendingUpload.ExpectedReference.WriteLock, Is.EqualTo("lock-1"));
            Assert.That(reopened.Current.CloudReference.ContentHash, Is.EqualTo(first.ContentHash));
            await ExpectFailure<InvalidOperationException>(reopened.BeginUploadSubmissionAsync(reopened.Current.PendingUpload));
        }

        [Test]
        public async Task CheckpointAsync_WhenChangedContentReusesPendingSnapshotId_RejectsIt()
        {
            PlayerProgressLocalSession session = await OpenAsync();
            PlayerProgressCheckpoint captured = await session.CheckpointAsync(Snapshot(1));
            await PrepareAsync(session);
            await session.CheckpointAsync(Snapshot(2));
            await ExpectFailure<ArgumentException>(session.CheckpointAsync(new PlayerProgressSnapshot(captured.Snapshot.Id,
                new[] { new PlayerProgressSection("wallet", 1, new byte[] { 3 }) })));
            Assert.That(session.Current.Revision, Is.EqualTo(2));
        }

        private static Task<PlayerProgressPendingUpload> PrepareAsync(PlayerProgressLocalSession session,
            byte[] envelope = null)
        {
            return session.PrepareUploadAsync(session.Current, Guid.NewGuid().ToString("N"),
                Guid.NewGuid().ToString("N"), envelope ?? Encoding.UTF8.GetBytes("opaque-envelope"));
        }

        private static PlayerProgressCloudReference Reference(PlayerProgressPendingUpload upload, string writeLock = "lock-1")
        {
            return new PlayerProgressCloudReference(upload.ProfileKey, upload.CandidateId, upload.SnapshotId,
                upload.ContentHash, writeLock);
        }

        private JObject ReadEnvelope()
        {
            return JObject.Parse(Encoding.UTF8.GetString(_storage.Values[Profile("a").StorageKey]));
        }

        private JObject ReadDocument()
        {
            return JObject.Parse(Encoding.UTF8.GetString(Convert.FromBase64String(ReadEnvelope()["Payload"].Value<string>())));
        }

        private void StoreDocument(JObject document, int schema)
        {
            byte[] payload = Encoding.UTF8.GetBytes(document.ToString(Formatting.None));
            using (SHA256 hash = SHA256.Create())
            {
                JObject envelope = new JObject
                {
                    ["FormatVersion"] = 2, ["SchemaVersion"] = schema,
                    ["Payload"] = Convert.ToBase64String(payload),
                    ["PayloadChecksum"] = Convert.ToBase64String(hash.ComputeHash(payload))
                };
                _storage.Values[Profile("a").StorageKey] = Encoding.UTF8.GetBytes(envelope.ToString(Formatting.None));
            }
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
