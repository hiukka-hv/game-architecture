using System;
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
        private void ReportIdentityFailure()
        {
            Report(new GamePlayerCloudDiagnostic(_diagnosticOperation, GamePlayerCloudStage.ValidateIdentity,
                GamePlayerCloudFailureKind.Authentication));
        }

        private void ReportReadResult(PlayerProgressCloudReadStatus status)
        {
            GamePlayerCloudFailureKind kind;
            switch (status)
            {
                case PlayerProgressCloudReadStatus.ObservedEmpty:
                case PlayerProgressCloudReadStatus.ObservedCandidates:
                    return;
                case PlayerProgressCloudReadStatus.Canceled:
                    kind = GamePlayerCloudFailureKind.Canceled;
                    break;
                case PlayerProgressCloudReadStatus.Timeout:
                    kind = GamePlayerCloudFailureKind.Timeout;
                    break;
                case PlayerProgressCloudReadStatus.StaleSession:
                case PlayerProgressCloudReadStatus.IdentityMismatch:
                    kind = GamePlayerCloudFailureKind.Authentication;
                    break;
                case PlayerProgressCloudReadStatus.LimitExceeded:
                    kind = GamePlayerCloudFailureKind.Capacity;
                    break;
                case PlayerProgressCloudReadStatus.InvalidData:
                case PlayerProgressCloudReadStatus.UnsupportedVersion:
                    kind = GamePlayerCloudFailureKind.InvalidData;
                    break;
                default:
                    kind = GamePlayerCloudFailureKind.Provider;
                    break;
            }
            Report(new GamePlayerCloudDiagnostic(_diagnosticOperation, GamePlayerCloudStage.ReadCloud,
                kind, readStatus: status));
        }

        private void ReportException(Exception exception, GamePlayerCloudStage? stage = null, bool secondary = false)
        {
            GamePlayerCloudStage failedStage = stage ?? _stage;
            GamePlayerCloudFailureKind kind;
            if (exception is OperationCanceledException)
            {
                kind = GamePlayerCloudFailureKind.Canceled;
            }
            else if (exception is PlayerProgressCapacityExceededException)
            {
                kind = GamePlayerCloudFailureKind.Capacity;
            }
            else if (exception is TimeoutException)
            {
                kind = GamePlayerCloudFailureKind.Timeout;
            }
            else
            {
                switch (failedStage)
                {
                    case GamePlayerCloudStage.SaveLocal:
                    case GamePlayerCloudStage.ReadDecision:
                    case GamePlayerCloudStage.WriteDecision:
                    case GamePlayerCloudStage.PrepareUpload:
                    case GamePlayerCloudStage.BeginSubmission:
                    case GamePlayerCloudStage.AcknowledgeUpload:
                    case GamePlayerCloudStage.CancelPreparedUpload:
                    case GamePlayerCloudStage.CancelUnsubmittedUpload:
                    case GamePlayerCloudStage.ReconcileConditionalUpload:
                        kind = GamePlayerCloudFailureKind.LocalPersistence;
                        break;
                    case GamePlayerCloudStage.CaptureRead:
                    case GamePlayerCloudStage.ReadCloud:
                    case GamePlayerCloudStage.CloseRead:
                    case GamePlayerCloudStage.CaptureWrite:
                    case GamePlayerCloudStage.Encode:
                    case GamePlayerCloudStage.WriteCloud:
                    case GamePlayerCloudStage.CloseWrite:
                        kind = GamePlayerCloudFailureKind.Provider;
                        break;
                    case GamePlayerCloudStage.ValidateImport:
                        kind = GamePlayerCloudFailureKind.InvalidData;
                        break;
                    case GamePlayerCloudStage.Reload:
                        kind = GamePlayerCloudFailureKind.Recovery;
                        break;
                    default:
                        kind = GamePlayerCloudFailureKind.InvalidState;
                        break;
                }
            }
            Report(new GamePlayerCloudDiagnostic(_diagnosticOperation, failedStage, kind, exception), secondary);
        }

        private void Report(GamePlayerCloudDiagnostic diagnostic, bool secondary = false)
        {
            if (LastDiagnostic != null && !secondary)
            {
                return;
            }
            LastDiagnostic = LastDiagnostic ?? diagnostic;
            try
            {
                LogLevel level = diagnostic.Kind == GamePlayerCloudFailureKind.Canceled
                    ? LogLevel.Information : LogLevel.Warning;
                if (_logging != null && _logging.IsEnabled(level))
                {
                    _logging.Log(level, diagnostic.ToString());
                }
            }
            catch (Exception)
            {
                // A failing diagnostics sink must not alter save ownership or hide the original failure.
            }
        }

        private void SetFailureState()
        {
            bool pending = _load.HasPendingReload || _completion != null ||
                _unsubmitted != null || _conditionalProof != null || _prepared != null;
            bool uncertain = _progress.IsOpen && _progress.Session.DurableCheckpoint.PendingUpload != null;
            SetState(pending ? CloudState.Recovery : uncertain ? CloudState.Unknown : CloudState.Unavailable,
                pending ? "ui.cloud.recovery" : uncertain ? "ui.cloud.unknown" : "ui.cloud.unavailable");
        }

        private void SetState(CloudState state, string key)
        {
            if (state != CloudState.UploadLimit)
            {
                _capacitySession = null;
                _capacityRevision = 0;
                _capacityInitial = false;
            }
            _state = state;
            _messageKey = key;
        }
    }
}
