using System;
using System.Threading;
using System.Threading.Tasks;
using Game.ApplicationRouting;
using UnityArchitect.Systems.Authentication;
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
        private PlayerProgressUploadSubmission _completion;
        private PlayerProgressCloudReference _confirmed;

        internal GamePlayerCloudProgressService(IPlayerAuthenticationService authentication,
            IPlayerProgressCloudSession cloud, IPlayerProgressCloudWriter writer,
            GamePlayerProgressService progress, GamePlayerProgressLoadFlow load, IVersionedSaveService save)
        {
            _authentication = authentication;
            _cloud = cloud;
            _writer = writer;
            _progress = progress;
            _load = load;
            _save = save;
        }

        internal bool IsBusy => _isBusy;
        internal bool BlocksAccountChange => _isBusy || _load.HasPendingReload || _completion != null;

        internal GamePlayerCloudProgressSnapshot Capture()
        {
            bool current = IsCurrent();
            bool canSave = current && !_isBusy && !_isStopping && _state == CloudState.Ready &&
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

        internal Task CheckAsync(CancellationToken token = default) => RunAsync(async () =>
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

        private Task CheckForDecisionAsync(CancellationToken token) => RunAsync(async () =>
        {
            RequireCurrent();
            SetState(CloudState.Checking, "ui.cloud.checking");
            await ObserveAsync(await ReadAsync(token), token, true);
        });

        internal Task DeferAsync(CancellationToken token = default) => RunAsync(async () =>
        {
            RequireCurrent();
            if (_state != CloudState.AwaitingLoad)
            {
                return;
            }
            await _save.SaveAsync(DecisionKey(), new Decision
            {
                LocalProfile = _progress.Session.Profile.StorageKey,
                IsDeferred = true
            }, 1, token);
            SetState(CloudState.Deferred, "ui.cloud.deferred");
        });

        internal Task ConfirmLoadAsync(IApplicationRouteRestart routes, CancellationToken token = default)
            => RunAsync(async () =>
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
            await _load.LoadCloudAsync(routes, _profile, accepted.Snapshot, accepted.Reference,
                local, revision, token);
            await ClearDecisionAsync();
            RequireCurrent();
            SetState(CloudState.Ready, "ui.cloud.loaded");
        });

        internal Task ConfirmInitialSaveAsync(IApplicationRouteRestart routes, CancellationToken token = default)
            => RunAsync(async () =>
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
            PlayerProgressCommitResult saved = await _progress.SaveAsync(token);
            if (!saved.Success)
            {
                throw new InvalidOperationException("Local save failed.");
            }
            PlayerProgressSnapshot copied = new PlayerProgressSnapshot(Guid.NewGuid().ToString("N"),
                local.DurableCheckpoint.Snapshot.Sections);
            _recoveryRoutes = routes;
            SetState(CloudState.Loading, "ui.cloud.loading");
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
            return RunAsync(() => SaveCoreAsync(token, false));
        }

        internal Task SaveLocalAsync(CancellationToken token = default) => RunAsync(async () =>
        {
            PlayerProgressCommitResult saved = await _progress.SaveAsync(token);
            if (!saved.Success)
            {
                throw new InvalidOperationException("Local save failed.");
            }
            // Local status is derived from the durable checkpoint; preserve the separate cloud decision.
        });

        internal Task RetryRecoveryAsync(CancellationToken token = default) => RunAsync(async () =>
        {
            RequireCurrent();
            if (_load.HasPendingReload)
            {
                await _load.RetryAsync(token);
                await ObserveAsync(await ReadAsync(token), token);
            }
            else if (_completion != null && _confirmed != null)
            {
                await _progress.Session.AcknowledgeUploadAsync(_completion, _completion.Upload.OperationId,
                    _confirmed, token);
                _completion = null;
                _confirmed = null;
                SetState(CloudState.Ready, "ui.cloud.saved");
            }
        });

        internal void Reset()
        {
            if (BlocksAccountChange)
            {
                throw new InvalidOperationException("Drain cloud work and recovery before changing accounts.");
            }
            _identity = null;
            _profile = null;
            _candidate = null;
            _completion = null;
            _confirmed = null;
            SetState(CloudState.Guest, "ui.cloud.guest");
        }

        internal async Task CloseAsync()
        {
            _isStopping = true;
            await _operation;
        }

        private async Task SaveCoreAsync(CancellationToken token, bool initial)
        {
            RequireCurrent();
            PlayerProgressSession session = _progress.Session;
            if (session.Profile.StorageKey != _profile.StorageKey || session.DurableCheckpoint.PendingUpload != null)
            {
                throw new InvalidOperationException("Cloud save requires this account's settled local profile.");
            }
            PlayerProgressCommitResult flushed = await _progress.SaveAsync(token);
            if (!flushed.Success)
            {
                throw new InvalidOperationException("Local save failed.");
            }
            PlayerProgressCheckpoint checkpoint = session.DurableCheckpoint;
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
            if (!_writer.TryCaptureWrite(out IPlayerProgressCloudWriteOperation operation))
            {
                throw new InvalidOperationException("Cloud writer is unavailable.");
            }
            try
            {
                if (!operation.IsCurrent || operation.Profile.StorageKey != session.Profile.StorageKey)
                {
                    throw new InvalidOperationException("Cloud write belongs to another account.");
                }
                string candidateId = checkpoint.CloudReference?.CandidateId ?? Guid.NewGuid().ToString("N");
                string operationId = Guid.NewGuid().ToString("N");
                byte[] envelope = operation.Encode(checkpoint.Snapshot, candidateId, operationId,
                    checkpoint.CloudReference);
                PlayerProgressPendingUpload prepared = await session.PrepareUploadAsync(checkpoint, candidateId,
                    operationId, envelope, checkpoint.CloudReference, token);
                PlayerProgressUploadSubmission submission = await session.BeginUploadSubmissionAsync(prepared, token);
                PlayerProgressCloudWriteResult result = await operation.WriteAsync(submission, token);
                if (result.Status != PlayerProgressCloudWriteStatus.Succeeded || !IsCurrent() || !operation.IsCurrent)
                {
                    SetState(CloudState.Unknown, "ui.cloud.unknown");
                    return;
                }
                _completion = submission;
                _confirmed = result.Reference;
                await session.AcknowledgeUploadAsync(submission, operationId, result.Reference);
                _completion = null;
                _confirmed = null;
                await ClearDecisionAsync();
                SetState(CloudState.Ready, "ui.cloud.saved");
            }
            finally
            {
                await operation.CloseAsync();
            }
        }

        private async Task<PlayerProgressCloudReadResult> ReadAsync(CancellationToken token)
        {
            RequireCurrent();
            if (!_cloud.TryCapture(out IPlayerProgressCloudReadOperation operation))
            {
                throw new InvalidOperationException("No authenticated cloud reader is available.");
            }
            try
            {
                PlayerProgressCloudReadResult result = await operation.ReadAsync(token);
                RequireCurrent();
                PlayerProgressProfile expected = new PlayerProgressProfile(_identity.EnvironmentId,
                    _identity.Authority, _identity.SubjectId, PlayerProgressProfileKind.Player);
                if (!operation.IsCurrent || result.Profile.StorageKey != expected.StorageKey)
                {
                    throw new InvalidOperationException("Cloud result belongs to an expired account.");
                }
                _profile = result.Profile;
                return result;
            }
            finally
            {
                await operation.CloseAsync();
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
                SetState(CloudState.Unknown, "ui.cloud.unknown");
                return;
            }
            if (result.Status == PlayerProgressCloudReadStatus.ObservedEmpty)
            {
                SetState(CloudState.Empty, "ui.cloud.empty");
                return;
            }
            if (result.Status != PlayerProgressCloudReadStatus.ObservedCandidates)
            {
                SetState(CloudState.Unavailable, "ui.cloud.unavailable");
                return;
            }
            if (result.Candidates.Count != 1)
            {
                SetState(CloudState.Conflict, "ui.cloud.conflict");
                return;
            }
            _candidate = result.Candidates[0];
            if (!_progress.Session.PrepareImport(_candidate.Snapshot, token).Success)
            {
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
            VersionedSaveLoadResult<Decision> decision = await _save.TryLoadAsync<Decision>(DecisionKey(), 1, token);
            RequireCurrent();
            bool deferred = !showDecision && decision.Success && decision.Value != null &&
                decision.Value.IsDeferred && decision.Value.LocalProfile == _decisionSession.Profile.StorageKey;
            SetState(deferred ? CloudState.Deferred : CloudState.AwaitingLoad,
                deferred ? "ui.cloud.deferred" : "ui.cloud.confirm_load");
        }

        private Task ClearDecisionAsync() => _save.SaveAsync(DecisionKey(), new Decision(), 1);
        private string DecisionKey() => _profile.StorageKey + "-cloud-decision";
        private bool IsCurrent() => _identity != null && ReferenceEquals(_identity, _authentication.CurrentSession);

        private void RequireCurrent()
        {
            if (_isStopping || !IsCurrent())
            {
                throw new InvalidOperationException("The authenticated cloud session changed.");
            }
        }

        private Task RunAsync(Func<Task> command)
        {
            if (_isBusy || _isStopping)
            {
                return Task.CompletedTask;
            }
            _isBusy = true;
            _operation = ExecuteAsync(command);
            return _operation;
        }

        private async Task ExecuteAsync(Func<Task> command)
        {
            try
            {
                await command();
            }
            catch (Exception)
            {
                bool pending = _load.HasPendingReload || _completion != null;
                bool uncertain = _progress.IsOpen && _progress.Session.DurableCheckpoint.PendingUpload != null;
                SetState(pending ? CloudState.Recovery : uncertain ? CloudState.Unknown : CloudState.Unavailable,
                    pending ? "ui.cloud.recovery" : uncertain ? "ui.cloud.unknown" : "ui.cloud.unavailable");
            }
            finally
            {
                _isBusy = false;
            }
        }

        private void SetState(CloudState state, string key)
        {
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
