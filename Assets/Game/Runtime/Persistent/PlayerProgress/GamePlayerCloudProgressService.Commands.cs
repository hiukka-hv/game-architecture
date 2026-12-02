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
    }
}
