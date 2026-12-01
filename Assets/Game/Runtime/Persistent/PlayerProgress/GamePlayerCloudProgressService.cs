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
    /// <summary>Owns cloud decisions, reload and writes. Authentication alone never grants upload consent.</summary>
    internal sealed class GamePlayerCloudProgressService
    {
        private readonly IPlayerAuthenticationService _authentication;
        private readonly IPlayerProgressCloudSession _cloud;
        private readonly IPlayerProgressCloudWriter _writer;
        private readonly GamePlayerProgressService _progress;
        private readonly GamePlayerProgressLoadFlow _load;
        private readonly IVersionedSaveService _save;
        private readonly ILogService _logging;
        private GamePlayerCloudOperation _diagnosticOperation;
        private GamePlayerCloudStage _stage;
        private PlayerAuthenticationSession _identity;
        private PlayerProgressProfile _profile;
        private PlayerProgressCloudCandidate _candidate;
        private PlayerProgressSession _decisionSession;
        private long _decisionRevision;
        private CloudState _state;
        private string _messageKey = "ui.cloud.guest";
        private bool _isBusy;
        private bool _isStopping;
        private Task _operation = Task.CompletedTask;
        private IApplicationRouteRestart _recoveryRoutes;
        private PlayerProgressPendingUpload _prepared;
        private PlayerProgressSession _preparedSession;
        private PlayerProgressUploadSubmission _completion;
        private PlayerProgressUploadSubmission _unsubmitted;
        private PlayerProgressSession _unsubmittedSession;
        private PlayerProgressConditionalUpdateProof _conditionalProof;
        private PlayerProgressSession _conditionalSession;
        private PlayerProgressCloudReference _confirmed;
        private PlayerProgressSession _capacitySession;
        private long _capacityRevision;
        private bool _capacityInitial;

        internal GamePlayerCloudProgressService(IPlayerAuthenticationService authentication,
            IPlayerProgressCloudSession cloud, IPlayerProgressCloudWriter writer,
            GamePlayerProgressService progress, GamePlayerProgressLoadFlow load, IVersionedSaveService save,
            ILogService logging = null)
        {
            _authentication = authentication;
            _cloud = cloud;
            _writer = writer;
            _progress = progress;
            _load = load;
            _save = save;
            _logging = logging;
        }

        internal GamePlayerCloudDiagnostic LastDiagnostic { get; private set; }

        internal bool IsBusy => _isBusy;
        internal bool BlocksAccountChange =>
            _isBusy || _load.HasPendingReload || _completion != null || _unsubmitted != null ||
            _conditionalProof != null || _prepared != null;

        internal GamePlayerCloudProgressSnapshot Capture()
        {
            bool current = IsCurrent();
            bool canRetryCapacity = _state == CloudState.UploadLimit && _progress.IsOpen &&
                ReferenceEquals(_capacitySession, _progress.Session) && _capacityRevision != _progress.Session.Revision;
            bool canSave = current && !_isBusy && !_isStopping && (_state == CloudState.Ready || canRetryCapacity) &&
                _progress.IsOpen && _progress.Session.Profile.StorageKey == _profile?.StorageKey &&
                _progress.Session.DurableCheckpoint.PendingUpload == null;
            bool hasLocalChanges = canSave && (_progress.Session.IsDirty ||
                _progress.Session.DurableCheckpoint.Snapshot.Id !=
                _progress.Session.DurableCheckpoint.CloudReference?.SnapshotId);
            string message = hasLocalChanges ? "ui.cloud.local_changes" : _messageKey;
            return new GamePlayerCloudProgressSnapshot(current ? _state : CloudState.Guest,
                _isBusy, canSave, current ? message : "ui.cloud.guest",
                _progress.IsOpen ? _progress.Session.IsDirty ? "ui.cloud.local_dirty" :
                    "ui.cloud.local_durable" : "ui.cloud.local_unavailable");
        }

        internal bool CanAutoRetryCheck =>
            !_isStopping && !_isBusy && _state == CloudState.Unavailable &&
            IsCurrent() && _profile != null && _progress.IsOpen &&
            _progress.Session.Profile.StorageKey == _profile.StorageKey &&
            _progress.Session.DurableCheckpoint.PendingUpload == null &&
            !BlocksAccountChange && LastDiagnostic != null &&
            (LastDiagnostic.Kind == GamePlayerCloudFailureKind.Timeout ||
             LastDiagnostic.Kind == GamePlayerCloudFailureKind.Provider);

        internal Task CheckAsync(CancellationToken token = default)
            => RunAsync(GamePlayerCloudOperation.Check, async () =>
        {
            _identity = _authentication.CurrentSession;
            _candidate = null;
            _profile = null;
            if (_identity == null)
            {
                SetState(CloudState.Guest, "ui.cloud.guest");
                return;
            }
            SetState(CloudState.Checking, "ui.cloud.checking");
            PlayerProgressCloudReadResult result = await ReadAsync(token);
            await ObserveAsync(result, token);
        });

        internal Task RequestLoadAsync(CancellationToken token = default) => CheckForDecisionAsync(token);

        private Task CheckForDecisionAsync(CancellationToken token)
            => RunAsync(GamePlayerCloudOperation.RequestLoad, async () =>
        {
            RequireCurrent();
            SetState(CloudState.Checking, "ui.cloud.checking");
            await ObserveAsync(await ReadAsync(token), token, true);
        });

        internal Task DeferAsync(CancellationToken token = default)
            => RunAsync(GamePlayerCloudOperation.Defer, async () =>
        {
            RequireCurrent();
            if (_state != CloudState.AwaitingLoad)
            {
                return;
            }
            _stage = GamePlayerCloudStage.WriteDecision;
            await _save.SaveAsync(DecisionKey(), new Decision
            {
                LocalProfile = _progress.Session.Profile.StorageKey,
                IsDeferred = true
            }, 1, token);
            SetState(CloudState.Deferred, "ui.cloud.deferred");
        });

        internal Task ConfirmLoadAsync(IApplicationRouteRestart routes, CancellationToken token = default)
            => RunAsync(GamePlayerCloudOperation.ConfirmLoad, async () =>
        {
            RequireCurrent();
            if (_state != CloudState.AwaitingLoad || _candidate == null)
            {
                return;
            }
            PlayerProgressCloudCandidate accepted = _candidate;
            PlayerProgressSession local = _decisionSession;
            long revision = _decisionRevision;
            SetState(CloudState.Loading, "ui.cloud.loading");
            PlayerProgressCloudReadResult fresh = await ReadAsync(token);
            if (fresh.Status != PlayerProgressCloudReadStatus.ObservedCandidates || fresh.Candidates.Count != 1 ||
                !SameReference(accepted.Reference, fresh.Candidates[0].Reference))
            {
                await ObserveAsync(fresh, token, true);
                return;
            }
            RequireCurrent();
            if (!ReferenceEquals(local, _progress.Session) || revision != local.Revision)
            {
                await ObserveAsync(fresh, token, true);
                return;
            }
            _recoveryRoutes = routes;
            _stage = GamePlayerCloudStage.Reload;
            await _load.LoadCloudAsync(routes, _profile, accepted.Snapshot, accepted.Reference,
                local, revision, token);
            await ClearDecisionAsync();
            RequireCurrent();
            SetState(CloudState.Ready, "ui.cloud.loaded");
        });

        internal Task ConfirmInitialSaveAsync(IApplicationRouteRestart routes, CancellationToken token = default)
            => RunAsync(GamePlayerCloudOperation.InitialSave, async () =>
        {
            RequireCurrent();
            if (_state != CloudState.Empty || !_progress.IsOpen ||
                _progress.Session.Profile.Kind != PlayerProgressProfileKind.Guest &&
                _progress.Session.Profile.StorageKey != _profile.StorageKey)
            {
                throw new InvalidOperationException("Another account's local data cannot seed this account.");
            }
            SetState(CloudState.Checking, "ui.cloud.checking");
            PlayerProgressCloudReadResult fresh = await ReadAsync(token);
            if (fresh.Status != PlayerProgressCloudReadStatus.ObservedEmpty)
            {
                await ObserveAsync(fresh, token, true);
                return;
            }
            PlayerProgressSession local = _progress.Session;
            await FlushLocalAsync(token);
            PlayerProgressSnapshot copied = new PlayerProgressSnapshot(Guid.NewGuid().ToString("N"),
                local.DurableCheckpoint.Snapshot.Sections);
            _recoveryRoutes = routes;
            SetState(CloudState.Loading, "ui.cloud.loading");
            _stage = GamePlayerCloudStage.Reload;
            await _load.LoadCloudAsync(routes, _profile, copied, null, local, local.Revision, token);
            RequireCurrent();
            // Route teardown may cancel the panel token. Accepted ownership is now persistent.
            await SaveCoreAsync(CancellationToken.None, true);
        });

        internal Task SaveAsync(CancellationToken token = default)
        {
            if (!Capture().CanSave)
            {
                return Task.CompletedTask;
            }
            bool initial = _state == CloudState.UploadLimit && _capacityInitial;
            return RunAsync(GamePlayerCloudOperation.Save, () => SaveCoreAsync(token, initial));
        }

        internal Task SaveLocalAsync(CancellationToken token = default)
            => RunAsync(GamePlayerCloudOperation.SaveLocal, async () =>
        {
            // Local status is derived from the durable checkpoint; preserve the separate cloud decision.
            await FlushLocalAsync(token);
        });

        internal Task RetryRecoveryAsync(CancellationToken token = default)
            => RunAsync(GamePlayerCloudOperation.RetryRecovery, async () =>
        {
            RequireCurrent();
            if (_load.HasPendingReload)
            {
                _stage = GamePlayerCloudStage.Reload;
                await _load.RetryAsync(token);
                await ObserveAsync(await ReadAsync(token), token);
            }
            else if (_prepared != null)
            {
                await CancelPreparedAsync(token);
                await ObserveAsync(await ReadAsync(token), token);
            }
            else if (_conditionalProof != null)
            {
                await ReconcileConditionalAsync(token);
                await ObserveAsync(await ReadAsync(token), token);
            }
            else if (_unsubmitted != null)
            {
                if (!ReferenceEquals(_unsubmittedSession, _progress.Session))
                {
                    throw new InvalidOperationException("Upload cleanup belongs to another local session.");
                }
                await TryCancelUnsubmittedAsync(_unsubmittedSession, _unsubmitted, token);
                await ObserveAsync(await ReadAsync(token), token);
            }
            else if (_completion != null && _confirmed != null)
            {
                _stage = GamePlayerCloudStage.AcknowledgeUpload;
                await _progress.Session.AcknowledgeUploadAsync(_completion, _completion.Upload.OperationId,
                    _confirmed, token);
                _completion = null;
                _confirmed = null;
                SetState(CloudState.Ready, "ui.cloud.saved");
            }
        });

        internal void Reset()
        {
            if (_isStopping || BlocksAccountChange)
            {
                throw new InvalidOperationException("Drain cloud work and recovery before changing accounts.");
            }
            LastDiagnostic = null;
            _identity = null;
            _profile = null;
            _candidate = null;
            _prepared = null;
            _preparedSession = null;
            _conditionalProof = null;
            _conditionalSession = null;
            _unsubmitted = null;
            _unsubmittedSession = null;
            _completion = null;
            _confirmed = null;
            SetState(CloudState.Guest, "ui.cloud.guest");
        }

        internal Task CloseAsync()
        {
            _isStopping = true;
            return _operation;
        }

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
            bool eligible = initial ? fresh.Status == PlayerProgressCloudReadStatus.ObservedEmpty :
                fresh.Status == PlayerProgressCloudReadStatus.ObservedCandidates && fresh.Candidates.Count == 1 &&
                SameReference(checkpoint.CloudReference, fresh.Candidates[0].Reference);
            if (!eligible)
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
            try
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
                byte[] envelope = operation.Encode(checkpoint.Snapshot, candidateId, operationId,
                    checkpoint.CloudReference);
                capacity?.ValidateEnvelope(envelope);
                _stage = GamePlayerCloudStage.PrepareUpload;
                PlayerProgressPendingUpload prepared = await session.PrepareUploadAsync(checkpoint, candidateId,
                    operationId, envelope, checkpoint.CloudReference, token);
                _prepared = prepared;
                _preparedSession = session;
                _stage = GamePlayerCloudStage.BeginSubmission;
                PlayerProgressUploadSubmission submission;
                try
                {
                    submission = await session.BeginUploadSubmissionAsync(prepared, token);
                }
                catch (Exception exception)
                {
                    ReportException(exception);
                    await CancelPreparedAsync(CancellationToken.None);
                    throw;
                }
                _prepared = null;
                _preparedSession = null;
                _stage = GamePlayerCloudStage.WriteCloud;
                PlayerProgressCloudWriteResult result;
                try
                {
                    result = await operation.WriteAsync(submission, token);
                }
                catch (Exception exception)
                {
                    ReportException(exception);
                    // Caller cancellation cannot abandon cleanup of a definitely unsent request.
                    await TryCancelUnsubmittedAsync(session, submission, CancellationToken.None);
                    throw;
                }
                if (result.Status != PlayerProgressCloudWriteStatus.Succeeded || !IsCurrent() || !operation.IsCurrent)
                {
                    GamePlayerCloudFailureKind kind = !IsCurrent() || !operation.IsCurrent
                        ? GamePlayerCloudFailureKind.Authentication
                        : result.Status == PlayerProgressCloudWriteStatus.Conflict
                            ? GamePlayerCloudFailureKind.Conflict : GamePlayerCloudFailureKind.Provider;
                    Report(new GamePlayerCloudDiagnostic(_diagnosticOperation, _stage, kind,
                        writeStatus: result.Status));
                    bool canceled = await TryCancelUnsubmittedAsync(session, submission, CancellationToken.None);
                    SetState(canceled ? CloudState.Unavailable : CloudState.Unknown,
                        canceled ? "ui.cloud.unavailable" : "ui.cloud.unknown");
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
            if (_progress.IsOpen && _progress.Session.Profile.StorageKey == result.Profile.StorageKey &&
                _progress.Session.DurableCheckpoint.PendingUpload != null)
            {
                Report(new GamePlayerCloudDiagnostic(_diagnosticOperation, GamePlayerCloudStage.ReadCloud,
                    GamePlayerCloudFailureKind.Unknown, readStatus: result.Status));
                bool recoveryPending = _unsubmitted != null || _conditionalProof != null ||
                    _completion != null || _prepared != null;
                SetState(recoveryPending ? CloudState.Recovery : CloudState.Unknown,
                    recoveryPending ? "ui.cloud.recovery" : "ui.cloud.unknown");
                return;
            }
            if (result.Status == PlayerProgressCloudReadStatus.ObservedEmpty)
            {
                SetState(CloudState.Empty, "ui.cloud.empty");
                return;
            }
            if (result.Status == PlayerProgressCloudReadStatus.LimitExceeded)
            {
                SetState(CloudState.ReadLimit, "ui.cloud.read_limit");
                return;
            }
            if (result.Status != PlayerProgressCloudReadStatus.ObservedCandidates)
            {
                SetState(CloudState.Unavailable, "ui.cloud.unavailable");
                return;
            }
            if (result.Candidates.Count != 1)
            {
                Report(new GamePlayerCloudDiagnostic(_diagnosticOperation, GamePlayerCloudStage.ValidateImport,
                    GamePlayerCloudFailureKind.Conflict, readStatus: result.Status));
                SetState(CloudState.Conflict, "ui.cloud.conflict");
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
        private string DecisionKey() => _profile.StorageKey + "-cloud-decision";
        private bool IsCurrent() => _identity != null && ReferenceEquals(_identity, _authentication.CurrentSession);

        private void RequireCurrent()
        {
            if (!IsCurrent())
            {
                ReportIdentityFailure();
                throw new InvalidOperationException("The authenticated cloud session changed.");
            }
        }

        private Task RunAsync(GamePlayerCloudOperation operation, Func<Task> command)
        {
            if (_isBusy || _isStopping)
            {
                return Task.CompletedTask;
            }
            LastDiagnostic = null;
            _diagnosticOperation = operation;
            _stage = GamePlayerCloudStage.ValidateState;
            _isBusy = true;
            TaskCompletionSource<bool> completion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            _operation = completion.Task;
            _ = CompleteOperationAsync(command, completion);
            return completion.Task;
        }

        private async Task CompleteOperationAsync(Func<Task> command, TaskCompletionSource<bool> completion)
        {
            try
            {
                await ExecuteAsync(command);
                completion.TrySetResult(true);
            }
            catch (Exception exception)
            {
                completion.TrySetException(exception);
            }
        }

        private async Task ExecuteAsync(Func<Task> command)
        {
            try
            {
                await command();
            }
            catch (OperationCanceledException exception)
            {
                ReportException(exception);
                SetFailureState();
            }
            catch (Exception exception)
            {
                ReportException(exception);
                SetFailureState();
            }
            finally
            {
                _isBusy = false;
            }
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

        private async Task CloseOperationAsync(Func<Task> close, GamePlayerCloudStage stage)
        {
            try
            {
                await close();
            }
            catch (Exception exception)
            {
                // Keep the primary record if the failed operation also fails to release its capability.
                ReportException(exception, stage, true);
                throw;
            }
        }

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

        internal static bool SameReference(PlayerProgressCloudReference left, PlayerProgressCloudReference right)
        {
            return left != null && right != null && left.ProfileKey == right.ProfileKey &&
                left.CandidateId == right.CandidateId && left.SnapshotId == right.SnapshotId &&
                left.ContentHash == right.ContentHash && left.WriteLock == right.WriteLock;
        }

        [Serializable]
        private sealed class Decision
        {
            public string LocalProfile;
            public bool IsDeferred;
        }
    }
}
