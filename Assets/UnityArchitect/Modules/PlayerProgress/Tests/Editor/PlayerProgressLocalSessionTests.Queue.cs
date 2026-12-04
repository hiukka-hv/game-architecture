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
    public sealed partial class PlayerProgressLocalSessionTests
    {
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
            Assert.ThrowsAsync<PlayerProgressCapacityExceededException>(async () => await reduced.OpenAsync().ConfigureAwait(false));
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
                checkpoint, Guid.NewGuid().ToString("N"), Guid.NewGuid().ToString("N"), new byte[101]).ConfigureAwait(false));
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
                async () => await session.OpenAsync().ConfigureAwait(false));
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
    }
}
