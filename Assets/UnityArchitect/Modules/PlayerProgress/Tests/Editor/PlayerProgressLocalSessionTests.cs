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
    public sealed partial class PlayerProgressLocalSessionTests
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
    }
}
