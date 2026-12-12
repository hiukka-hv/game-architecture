using System;
using System.Threading;
using System.Threading.Tasks;
using Game.ApplicationRouting;
using UnityArchitect.Systems.Authentication;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.PlayerProgress;
using UnityArchitect.Systems.Save;
using CloudState = Game.Persistent.GamePlayerCloudProgressSnapshot.State;

namespace Game.Persistent
{
    internal sealed partial class GamePlayerCloudProgressService
    {
        private async Task SaveCoreAsync(CancellationToken token, bool initial)
        {
            RequireCurrent();
            PlayerProgressSession session = _progress.Session;

            if (session.Profile.StorageKey != _profile.StorageKey || session.DurableCheckpoint.PendingUpload != null)
            {
                throw new InvalidOperationException("Cloud save requires this account's settled local profile.");
            }

            await FlushLocalAsync(token);
            PlayerProgressCheckpoint checkpoint = session.DurableCheckpoint;
            long capturedRuntimeRevision = session.DurableRuntimeRevision;

            if (!initial && !checkpoint.IsPending)
            {
                SetState(CloudState.Ready, "ui.cloud.saved");
                return;
            }

            SetState(CloudState.Saving, "ui.cloud.saving");
            PlayerProgressCloudReadResult fresh = await ReadAsync(token);

            if (!IsEligibleToWrite(fresh, checkpoint, initial))
            {
                await ObserveAsync(fresh, token, true);
                return;
            }

            RequireCurrent();
            _stage = GamePlayerCloudStage.CaptureWrite;

            if (!_writer.TryCaptureWrite(out IPlayerProgressCloudWriteOperation operation))
            {
                throw new InvalidOperationException("Cloud writer is unavailable.");
            }

            await UploadWithRecoveryAsync(session, checkpoint, operation, capturedRuntimeRevision, initial, token);
        }

        private async Task UploadWithRecoveryAsync(PlayerProgressSession session, PlayerProgressCheckpoint checkpoint,
            IPlayerProgressCloudWriteOperation operation, long capturedRuntimeRevision, bool initial,
            CancellationToken token)
        {
            try
            {
                await UploadAsync(session, checkpoint, operation, token);
            }
            catch (PlayerProgressCapacityExceededException exception)
                when (session.DurableCheckpoint.PendingUpload == null)
            {
                ReportException(exception);
                // This baseline was verified above and no send capability was staged. Only this
                // local revision is blocked; later data must pass the same fresh baseline check.
                _capacitySession = session;
                _capacityRevision = capturedRuntimeRevision;
                _capacityInitial = initial;
                SetState(CloudState.UploadLimit, "ui.cloud.upload_limit");
            }
            catch (Exception exception)
            {
                ReportException(exception);
                throw;
            }
            finally
            {
                await CloseOperationAsync(operation.CloseAsync, GamePlayerCloudStage.CloseWrite);
            }
        }

        /// <summary>
        /// A first save needs an empty cloud; a later save needs exactly the one candidate this device last saw.
        /// </summary>
        private static bool IsEligibleToWrite(
            PlayerProgressCloudReadResult fresh,
            PlayerProgressCheckpoint checkpoint,
            bool initial)
        {
            if (initial)
            {
                return fresh.Status == PlayerProgressCloudReadStatus.ObservedEmpty;
            }

            return fresh.Status == PlayerProgressCloudReadStatus.ObservedCandidates &&
                   fresh.Candidates.Count == 1 &&
                   SameReference(checkpoint.CloudReference, fresh.Candidates[0].Reference);
        }

        /// <summary>Encodes, stages, sends and acknowledges one upload; each step records its stage for diagnostics.</summary>
        private async Task UploadAsync(
            PlayerProgressSession session,
            PlayerProgressCheckpoint checkpoint,
            IPlayerProgressCloudWriteOperation operation,
            CancellationToken token)
        {
            if (!operation.IsCurrent || operation.Profile.StorageKey != session.Profile.StorageKey)
            {
                ReportIdentityFailure();
                throw new InvalidOperationException("Cloud write belongs to another account.");
            }

            _stage = GamePlayerCloudStage.Encode;
            PlayerProgressCloudCapacity capacity = (operation as IPlayerProgressCloudCapacitySource)?.Capacity;
            capacity?.ValidateSnapshot(checkpoint.Snapshot);
            string candidateId = checkpoint.CloudReference?.CandidateId ?? Guid.NewGuid().ToString("N");
            string operationId = Guid.NewGuid().ToString("N");
            byte[] envelope = operation.Encode(checkpoint.Snapshot, candidateId, operationId, checkpoint.CloudReference);
            capacity?.ValidateEnvelope(envelope);

            _stage = GamePlayerCloudStage.PrepareUpload;
            PlayerProgressPendingUpload prepared = await session.PrepareUploadAsync(
                checkpoint,
                candidateId,
                operationId,
                envelope,
                checkpoint.CloudReference,
                token);
            _prepared = prepared;
            _preparedSession = session;

            PlayerProgressUploadSubmission submission = await BeginSubmissionAsync(session, prepared, token);
            PlayerProgressCloudWriteResult result = await WriteCloudAsync(session, operation, submission, token);

            if (result.Status != PlayerProgressCloudWriteStatus.Succeeded || !IsCurrent() || !operation.IsCurrent)
            {
                await HandleWriteFailureAsync(session, operation, submission, result);
                return;
            }

            _completion = submission;
            _confirmed = result.Reference;
            _stage = GamePlayerCloudStage.AcknowledgeUpload;
            await session.AcknowledgeUploadAsync(submission, operationId, result.Reference);
            _completion = null;
            _confirmed = null;
            await ClearDecisionAsync();
            SetState(CloudState.Ready, "ui.cloud.saved");
        }

        private async Task<PlayerProgressUploadSubmission> BeginSubmissionAsync(
            PlayerProgressSession session,
            PlayerProgressPendingUpload prepared,
            CancellationToken token)
        {
            _stage = GamePlayerCloudStage.BeginSubmission;

            try
            {
                PlayerProgressUploadSubmission submission = await session.BeginUploadSubmissionAsync(prepared, token);
                _prepared = null;
                _preparedSession = null;
                return submission;
            }
            catch (Exception exception)
            {
                ReportException(exception);
                await CancelPreparedAsync(CancellationToken.None);
                throw;
            }
        }

        private async Task<PlayerProgressCloudWriteResult> WriteCloudAsync(
            PlayerProgressSession session,
            IPlayerProgressCloudWriteOperation operation,
            PlayerProgressUploadSubmission submission,
            CancellationToken token)
        {
            _stage = GamePlayerCloudStage.WriteCloud;

            try
            {
                return await operation.WriteAsync(submission, token);
            }
            catch (Exception exception)
            {
                ReportException(exception);
                // Caller cancellation cannot abandon cleanup of a definitely unsent request.
                await TryCancelUnsubmittedAsync(session, submission, CancellationToken.None);
                throw;
            }
        }

        private async Task HandleWriteFailureAsync(
            PlayerProgressSession session,
            IPlayerProgressCloudWriteOperation operation,
            PlayerProgressUploadSubmission submission,
            PlayerProgressCloudWriteResult result)
        {
            bool identityLost = !IsCurrent() || !operation.IsCurrent;
            GamePlayerCloudFailureKind kind = identityLost
                ? GamePlayerCloudFailureKind.Authentication
                : result.Status == PlayerProgressCloudWriteStatus.Conflict
                    ? GamePlayerCloudFailureKind.Conflict
                    : GamePlayerCloudFailureKind.Provider;
            Report(new GamePlayerCloudDiagnostic(_diagnosticOperation, _stage, kind, writeStatus: result.Status));

            bool canceled = await TryCancelUnsubmittedAsync(session, submission, CancellationToken.None);
            SetState(
                canceled ? CloudState.Unavailable : CloudState.Unknown,
                canceled ? "ui.cloud.unavailable" : "ui.cloud.unknown");
        }

        private async Task CancelPreparedAsync(CancellationToken token)
        {
            _stage = GamePlayerCloudStage.CancelPreparedUpload;
            try
            {
                if (!ReferenceEquals(_preparedSession, _progress.Session))
                {
                    throw new InvalidOperationException("Preparation cleanup belongs to another local session.");
                }
                await _preparedSession.CancelPreparedUploadAsync(_prepared, token);
                _prepared = null;
                _preparedSession = null;
            }
            catch (Exception exception)
            {
                ReportException(exception, _stage, true);
                throw;
            }
        }

        private async Task<bool> TryCancelUnsubmittedAsync(
            PlayerProgressSession session,
            PlayerProgressUploadSubmission submission,
            CancellationToken token)
        {
            // Preserve the original write failure while exposing cleanup failure to diagnostics.
            _unsubmittedSession = session;
            _unsubmitted = submission;
            _stage = GamePlayerCloudStage.CancelUnsubmittedUpload;
            try
            {
                bool canceled = await session.TryCancelUnsubmittedUploadAsync(submission, token);
                _unsubmitted = null;
                _unsubmittedSession = null;
                return canceled;
            }
            catch (Exception exception)
            {
                ReportException(exception, _stage, true);
                throw;
            }
        }

        private async Task ReconcileConditionalAsync(CancellationToken token)
        {
            RequireCurrent();
            _stage = GamePlayerCloudStage.ReconcileConditionalUpload;
            if (!ReferenceEquals(_conditionalSession, _progress.Session))
            {
                throw new InvalidOperationException("Conditional recovery belongs to another local session.");
            }
            await _conditionalSession.ReconcileConditionalUploadAsync(_conditionalProof, token);
            _conditionalProof = null;
            _conditionalSession = null;
        }

        private async Task FlushLocalAsync(CancellationToken token)
        {
            _stage = GamePlayerCloudStage.SaveLocal;
            PlayerProgressCommitResult result = await _progress.SaveAsync(token);
            if (!result.Success)
            {
                Report(new GamePlayerCloudDiagnostic(_diagnosticOperation, _stage,
                    GamePlayerCloudFailureKind.LocalPersistence, commitStatus: result.Status,
                    preparationStatus: result.Preparation?.Status, loadStatus: result.LoadStatus));
                throw new InvalidOperationException("Local save failed.");
            }
        }
    }
}
