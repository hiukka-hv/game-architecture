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
        private async Task<PlayerProgressCloudReadResult> ReadAsync(CancellationToken token)
        {
            RequireCurrent();
            _stage = GamePlayerCloudStage.CaptureRead;
            if (!_cloud.TryCapture(out IPlayerProgressCloudReadOperation operation))
            {
                throw new InvalidOperationException("No authenticated cloud reader is available.");
            }
            try
            {
                _stage = GamePlayerCloudStage.ReadCloud;
                PlayerProgressCloudReadResult result = await operation.ReadAsync(token);
                RequireCurrent();
                PlayerProgressProfile expected = new PlayerProgressProfile(_identity.EnvironmentId,
                    _identity.Authority, _identity.SubjectId, PlayerProgressProfileKind.Player);
                if (!operation.IsCurrent || result.Profile.StorageKey != expected.StorageKey)
                {
                    ReportIdentityFailure();
                    throw new InvalidOperationException("Cloud result belongs to an expired account.");
                }
                ReportReadResult(result.Status);
                _profile = result.Profile;
                token.ThrowIfCancellationRequested();
                if (_conditionalProof == null && _unsubmitted == null && _completion == null &&
                    _progress.IsOpen && _progress.Session.Profile.StorageKey == _profile.StorageKey &&
                    _progress.Session.DurableCheckpoint.PendingUpload != null &&
                    operation is IPlayerProgressConditionalUpdateRecoveryOperation recovery &&
                    recovery.TryVerifyConditionalUpdate(_progress.Session.DurableCheckpoint.PendingUpload,
                        result, out PlayerProgressConditionalUpdateProof proof))
                {
                    RequireCurrent();
                    if (!operation.IsCurrent)
                    {
                        throw new InvalidOperationException("Conditional recovery observation expired.");
                    }
                    _conditionalSession = _progress.Session;
                    _conditionalProof = proof;
                    await ReconcileConditionalAsync(token);
                }
                return result;
            }
            catch (Exception exception)
            {
                ReportException(exception);
                throw;
            }
            finally
            {
                await CloseOperationAsync(operation.CloseAsync, GamePlayerCloudStage.CloseRead);
            }
        }

        private async Task ObserveAsync(PlayerProgressCloudReadResult result, CancellationToken token,
            bool showDecision = false)
        {
            RequireCurrent();
            _candidate = null;
            if (TryObserveWithoutCandidate(result))
            {
                return;
            }
            _candidate = result.Candidates[0];
            _stage = GamePlayerCloudStage.ValidateImport;
            PlayerProgressPreparationResult preparation = _progress.Session.PrepareImport(_candidate.Snapshot, token);
            if (!preparation.Success)
            {
                Report(new GamePlayerCloudDiagnostic(_diagnosticOperation, _stage,
                    GamePlayerCloudFailureKind.InvalidData, preparationStatus: preparation.Status));
                SetState(CloudState.Unavailable, "ui.cloud.unavailable");
                return;
            }
            if (!showDecision && _progress.IsOpen && _progress.Session.Profile.StorageKey == _profile.StorageKey &&
                SameReference(_progress.Session.DurableCheckpoint.CloudReference, _candidate.Reference))
            {
                SetState(CloudState.Ready, "ui.cloud.ready");
                return;
            }
            await ObserveDecisionAsync(showDecision, token);
        }

        /// <summary>Publishes the state for reads that yield no single candidate; true when the read was consumed.</summary>
        private bool TryObserveWithoutCandidate(PlayerProgressCloudReadResult result)
        {
            if (_progress.IsOpen && _progress.Session.Profile.StorageKey == result.Profile.StorageKey &&
                _progress.Session.DurableCheckpoint.PendingUpload != null)
            {
                Report(new GamePlayerCloudDiagnostic(_diagnosticOperation, GamePlayerCloudStage.ReadCloud,
                    GamePlayerCloudFailureKind.Unknown, readStatus: result.Status));
                bool recoveryPending = _unsubmitted != null || _conditionalProof != null ||
                    _completion != null || _prepared != null;
                SetState(recoveryPending ? CloudState.Recovery : CloudState.Unknown,
                    recoveryPending ? "ui.cloud.recovery" : "ui.cloud.unknown");
                return true;
            }
            if (result.Status == PlayerProgressCloudReadStatus.ObservedEmpty)
            {
                SetState(CloudState.Empty, "ui.cloud.empty");
                return true;
            }
            if (result.Status == PlayerProgressCloudReadStatus.LimitExceeded)
            {
                SetState(CloudState.ReadLimit, "ui.cloud.read_limit");
                return true;
            }
            if (result.Status != PlayerProgressCloudReadStatus.ObservedCandidates)
            {
                SetState(CloudState.Unavailable, "ui.cloud.unavailable");
                return true;
            }
            if (result.Candidates.Count != 1)
            {
                Report(new GamePlayerCloudDiagnostic(_diagnosticOperation, GamePlayerCloudStage.ValidateImport,
                    GamePlayerCloudFailureKind.Conflict, readStatus: result.Status));
                SetState(CloudState.Conflict, "ui.cloud.conflict");
                return true;
            }
            return false;
        }

        private async Task ObserveDecisionAsync(bool showDecision, CancellationToken token)
        {
            _decisionSession = _progress.Session;
            _decisionRevision = _decisionSession.Revision;
            _stage = GamePlayerCloudStage.ReadDecision;
            VersionedSaveLoadResult<Decision> decision = await _save.TryLoadAsync<Decision>(DecisionKey(), 1, token);
            RequireCurrent();
            if (!decision.Success && decision.Status != VersionedSaveLoadStatus.NotFound)
            {
                Report(new GamePlayerCloudDiagnostic(_diagnosticOperation, _stage,
                    GamePlayerCloudFailureKind.LocalPersistence, loadStatus: decision.Status));
            }
            bool deferred = !showDecision && decision.Success && decision.Value != null &&
                decision.Value.IsDeferred && decision.Value.LocalProfile == _decisionSession.Profile.StorageKey;
            SetState(deferred ? CloudState.Deferred : CloudState.AwaitingLoad,
                deferred ? "ui.cloud.deferred" : "ui.cloud.confirm_load");
        }

        private Task ClearDecisionAsync()
        {
            _stage = GamePlayerCloudStage.WriteDecision;
            return _save.SaveAsync(DecisionKey(), new Decision(), 1);
        }
    }
}
