using System;
using System.Threading;
using System.Threading.Tasks;
using UnityArchitect.Systems.Save;

namespace UnityArchitect.Systems.PlayerProgress
{
    public sealed partial class PlayerProgressLocalSession
    {
        /// <summary>
        /// Persist the exact encoded checkpoint before submission. Caller validates envelope semantics and auth.
        /// A legacy unresolved baseline, guest or QA profile cannot prepare a cloud upload.
        /// </summary>
        public async Task<PlayerProgressPendingUpload> PrepareUploadAsync(PlayerProgressCheckpoint captured,
            string candidateId, string operationId, byte[] envelope,
            PlayerProgressCloudReference expectedReference = null, CancellationToken cancellationToken = default)
        {
            if (captured == null || !ReferenceEquals(captured.SessionIdentity, _sessionIdentity))
            {
                throw new ArgumentException("Upload checkpoint belongs to another session.", nameof(captured));
            }
            PlayerProgressPendingUpload upload = new PlayerProgressPendingUpload(Profile.StorageKey,
                candidateId, operationId, captured.Snapshot.Id, captured.Revision, envelope, expectedReference,
                PlayerProgressUploadState.Prepared, _maximumEnvelopeBytes);
            await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                RequireOpened();
                cancellationToken.ThrowIfCancellationRequested();
                if (Profile.Kind != PlayerProgressProfileKind.Player || _current == null ||
                    _current.PendingUpload != null || _current.IsCloudBaselineUnresolved ||
                    captured.Revision > _current.Revision || captured.Revision <= _current.AcknowledgedRevision ||
                    captured.CloudRevision != _current.CloudRevision ||
                    !SameReference(expectedReference, _current.CloudReference))
                {
                    throw new InvalidOperationException("Upload requires an eligible checkpoint and exact cloud base.");
                }
                await PersistAsync(WithUpload(upload), cancellationToken).ConfigureAwait(false);
                _preparedUpload = upload;
                return upload;
            }
            finally
            {
                _gate.Release();
            }
        }

        /// <summary>
        /// Cancel this session's exact live preparation before submission. A failed local commit
        /// retains ownership for retry. Restored intent alone cannot authorize cancellation.
        /// </summary>
        public async Task CancelPreparedUploadAsync(PlayerProgressPendingUpload prepared,
            CancellationToken cancellationToken = default)
        {
            if (prepared == null)
            {
                throw new ArgumentNullException(nameof(prepared));
            }
            await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                RequireOpened();
                cancellationToken.ThrowIfCancellationRequested();
                if (!ReferenceEquals(prepared, _preparedUpload) ||
                    !ReferenceEquals(prepared, _current?.PendingUpload) ||
                    prepared.State != PlayerProgressUploadState.Prepared)
                {
                    throw new InvalidOperationException("Cancellation requires this session's live preparation.");
                }
                await PersistAsync(WithUpload(null), cancellationToken).ConfigureAwait(false);
                _preparedUpload = null;
            }
            finally
            {
                _gate.Release();
            }
        }

        /// <summary>Persist submission uncertainty before returning one live send capability.</summary>
        public async Task<PlayerProgressUploadSubmission> BeginUploadSubmissionAsync(
            PlayerProgressPendingUpload prepared, CancellationToken cancellationToken = default)
        {
            await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                RequireOpened();
                cancellationToken.ThrowIfCancellationRequested();
                if (prepared == null || !ReferenceEquals(prepared, _preparedUpload) ||
                    !ReferenceEquals(prepared, _current?.PendingUpload) ||
                    prepared.State != PlayerProgressUploadState.Prepared)
                {
                    throw new InvalidOperationException("Only the original live preparation can start submission.");
                }
                PlayerProgressPendingUpload submitted = prepared.WithState(PlayerProgressUploadState.MayHaveSubmitted);
                await PersistAsync(WithUpload(submitted), cancellationToken).ConfigureAwait(false);
                _preparedUpload = null;
                PlayerProgressUploadSubmission submission = new PlayerProgressUploadSubmission(_sessionIdentity, submitted);
                Volatile.Write(ref _submission, submission);
                if (Volatile.Read(ref _closeRequested) != 0)
                {
                    submission.Revoke();
                }
                return submission;
            }
            finally
            {
                _gate.Release();
            }
        }

        /// <summary>
        /// Cancel only this live session's unacquired send capability. Returns false if sending
        /// already acquired ownership. A persistence failure retains the revoked capability for
        /// local retry; restored journal fields never establish permission to cancel a send.
        /// </summary>
        public async Task<bool> TryCancelUnsubmittedUploadAsync(
            PlayerProgressUploadSubmission submission,
            CancellationToken cancellationToken = default)
        {
            if (submission == null)
            {
                throw new ArgumentNullException(nameof(submission));
            }
            await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                RequireOpened();
                cancellationToken.ThrowIfCancellationRequested();
                if (!ReferenceEquals(submission, _submission) ||
                    !ReferenceEquals(submission.SessionIdentity, _sessionIdentity) ||
                    _current?.PendingUpload?.OperationId != submission.Upload.OperationId)
                {
                    throw new InvalidOperationException("Cancellation requires this session's live submission.");
                }
                if (!submission.TryRevokeUnacquired())
                {
                    return false;
                }
                await PersistAsync(WithUpload(null), cancellationToken).ConfigureAwait(false);
                _submission = null;
                return true;
            }
            finally
            {
                _gate.Release();
            }
        }

        /// <summary>
        /// Reconcile a provider-certified conditional update, including after reopening the journal.
        /// Only the frozen upload revision is acknowledged; newer checkpoints remain independent.
        /// A failed local write may retry the same proof without acquiring network send permission.
        /// </summary>
        public async Task<PlayerProgressCheckpoint> ReconcileConditionalUploadAsync(
            PlayerProgressConditionalUpdateProof proof,
            CancellationToken cancellationToken = default)
        {
            if (proof == null)
            {
                throw new ArgumentNullException(nameof(proof));
            }
            await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                RequireOpened();
                cancellationToken.ThrowIfCancellationRequested();
                PlayerProgressPendingUpload upload = RequirePending(proof.OperationId, proof.ObservedReference);
                if (upload.State == PlayerProgressUploadState.Prepared || upload.ExpectedReference == null ||
                    !SameReference(upload.ExpectedReference, proof.ExpectedReference) ||
                    !SameReference(_current.CloudReference, proof.ExpectedReference))
                {
                    throw new InvalidOperationException("Proof does not match the pending conditional update base.");
                }
                PlayerProgressCheckpoint next = new PlayerProgressCheckpoint(_sessionIdentity,
                    _current.Revision, upload.Revision, proof.ObservedReference.WriteLock, upload.SnapshotId,
                    _current.Snapshot, proof.ObservedReference);
                await PersistAsync(next, cancellationToken).ConfigureAwait(false);
                _submission?.Revoke();
                _submission = null;
                _preparedUpload = null;
                return next;
            }
            finally
            {
                _gate.Release();
            }
        }

        /// <summary>Record exact payload presence only. This never clears pending state or grants another send.</summary>
        public async Task<PlayerProgressCheckpoint> ObserveUploadAsync(string operationId,
            PlayerProgressCloudReference observedReference, CancellationToken cancellationToken = default)
        {
            await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                RequireOpened();
                cancellationToken.ThrowIfCancellationRequested();
                PlayerProgressPendingUpload upload = RequirePending(operationId, observedReference);
                if (upload.State == PlayerProgressUploadState.Prepared)
                {
                    throw new InvalidOperationException("An unsubmitted intent cannot record a submitted observation.");
                }
                if (upload.State == PlayerProgressUploadState.PayloadObserved)
                {
                    return _current;
                }
                PlayerProgressCheckpoint next = WithUpload(upload.WithState(PlayerProgressUploadState.PayloadObserved));
                await PersistAsync(next, cancellationToken).ConfigureAwait(false);
                return next;
            }
            finally
            {
                _gate.Release();
            }
        }

        /// <summary>
        /// Caller must supply a settled, validated provider completion, not a read-back or timeout.
        /// A failed local commit may retry this method with the same completion, never the network send.
        /// </summary>
        public async Task<PlayerProgressCheckpoint> AcknowledgeUploadAsync(PlayerProgressUploadSubmission submission,
            string operationId, PlayerProgressCloudReference confirmedReference,
            CancellationToken cancellationToken = default)
        {
            await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                RequireOpened();
                cancellationToken.ThrowIfCancellationRequested();
                if (submission == null || !ReferenceEquals(submission, _submission) ||
                    !ReferenceEquals(submission.SessionIdentity, _sessionIdentity) || !submission.WasAcquired)
                {
                    throw new InvalidOperationException("Acknowledgment requires this session's acquired submission.");
                }
                PlayerProgressPendingUpload upload = RequirePending(operationId, confirmedReference);
                if (submission.Upload.OperationId != operationId ||
                    !submission.Upload.MatchesPayload(confirmedReference) ||
                    !SameReference(upload.ExpectedReference, _current.CloudReference))
                {
                    throw new InvalidOperationException("Completion does not match the live operation or cloud base.");
                }
                if (submission.ConfirmedReference != null && !submission.ConfirmedReference.Matches(confirmedReference))
                {
                    throw new InvalidOperationException("Local acknowledgment retry must retain the exact completion.");
                }
                submission.ConfirmedReference = confirmedReference;
                PlayerProgressCheckpoint next = new PlayerProgressCheckpoint(_sessionIdentity,
                    _current.Revision, upload.Revision, confirmedReference.WriteLock, upload.SnapshotId,
                    _current.Snapshot, confirmedReference);
                await PersistAsync(next, cancellationToken).ConfigureAwait(false);
                _submission = null;
                return next;
            }
            finally
            {
                _gate.Release();
            }
        }

        private PlayerProgressPendingUpload RequirePending(string operationId, PlayerProgressCloudReference reference)
        {
            PlayerProgressPendingUpload upload = _current?.PendingUpload;
            if (upload == null || upload.OperationId != operationId || !upload.MatchesPayload(reference))
            {
                throw new InvalidOperationException("Observation does not match the pending upload.");
            }
            return upload;
        }

        private PlayerProgressCheckpoint WithUpload(PlayerProgressPendingUpload upload)
        {
            return new PlayerProgressCheckpoint(_sessionIdentity, _current.Revision, _current.AcknowledgedRevision,
                _current.CloudRevision, _current.CloudSnapshotId, _current.Snapshot, _current.CloudReference, upload);
        }
    }
}
