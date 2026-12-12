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
    internal sealed partial class GamePlayerCloudProgressService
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
