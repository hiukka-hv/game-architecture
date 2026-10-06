using System;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Game.Debugging;
using UnityArchitect.Platforms.Unity.Scene;
using UnityArchitect.Systems.PlayerProgress;
using UnityArchitect.Systems.Save;

namespace Game.Persistent
{
    // Application-thread lifecycle/composition adapter, not a second progress cache or transaction engine.
    internal sealed class GamePlayerProgressService : ISceneServiceLifetime
    {
        private readonly GamePlayerProgressCatalog _catalog;
        private readonly IVersionedSaveService _save;
        private readonly GamePlayerProgressSelectionStore _selection;
        private PlayerProgressProfile _startupGuest;
        private readonly DebugDataEditorRegistry _editors;
        private readonly SemaphoreSlim _lifecycleGate = new SemaphoreSlim(1, 1);
        private PlayerProgressSession _session;
        private IDebugDataEditor[] _registered;
        private int _registeredCount;
        private bool _isStopping;
        private bool _isStopped;
        private int _operationCount;
        private TaskCompletionSource<bool> _operationsDrained;
        private Reload _reload;

        public GamePlayerProgressService(GamePlayerProgressCatalog catalog, IVersionedSaveService save,
            DebugDataEditorRegistry editors = null, GamePlayerProgressSelectionStore selection = null)
        {
            _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
            _save = save ?? throw new ArgumentNullException(nameof(save));
            _editors = editors;
            _selection = selection ?? new GamePlayerProgressSelectionStore(save);
        }

        public bool IsOpen => !_isStopping && !_isStopped && _session != null &&
            (_reload == null || _reload.IsReopened);
        public bool CanEditData => IsOpen && _reload == null && _operationCount == 0;
        internal bool CanChangeExternalData => IsOpen && _reload == null;

        public PlayerProgressSession Session => IsOpen
            ? _session : throw new InvalidOperationException("No active player progress session.");

        public event Action Changed;

        // Explicit adapters for applied external state; ordinary DTOs live in the session directly.
        internal event Action<PlayerProgressDraft> CapturingData;
        internal event Action<PlayerProgressSession> RestoringData;

        public UniTask InitializeAsync(CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return UniTask.CompletedTask;
        }

        internal async Task OpenStartupAsync(PlayerProgressProfile guest,
            CancellationToken cancellationToken = default)
        {
            if (_startupGuest != null && _startupGuest.StorageKey != guest?.StorageKey)
            {
                throw new InvalidOperationException("The local startup context cannot change while progress is open.");
            }
            PlayerProgressProfile selected = await _selection.ReadAsync(guest, cancellationToken);
            await OpenAsync(selected, initializeIfMissing: selected.StorageKey == guest.StorageKey,
                cancellationToken: cancellationToken);
            _startupGuest = guest;
        }

        private Task RememberSelectionAsync(PlayerProgressProfile profile)
        {
            // Direct diagnostic/test owners may deliberately open a profile without selecting startup ownership.
            return _startupGuest == null ? Task.CompletedTask :
                profile.Kind == PlayerProgressProfileKind.QaCopy
                    ? _selection.WriteQaAsync(_startupGuest, profile, _reload.Original.Profile)
                    : _selection.WriteAsync(_startupGuest, profile);
        }

        internal Task RememberStartupProfileAsync(PlayerProgressProfile profile)
        {
            return _startupGuest == null ? Task.CompletedTask : _selection.WriteAsync(_startupGuest, profile);
        }

        public async Task OpenAsync(PlayerProgressProfile profile, bool initializeIfMissing = false,
            CancellationToken cancellationToken = default)
        {
            if (profile == null)
            {
                throw new ArgumentNullException(nameof(profile));
            }
            if (initializeIfMissing && profile.Kind != PlayerProgressProfileKind.Guest)
            {
                throw new InvalidOperationException(
                    "Only an explicit local guest creation may initialize defaults here.");
            }
            await _lifecycleGate.WaitAsync(cancellationToken);
            try
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (_isStopping || _isStopped || _reload != null)
                {
                    throw new InvalidOperationException("Progress owner is stopping or stopped.");
                }
                if (_session != null)
                {
                    if (_session.Profile.StorageKey != profile.StorageKey)
                    {
                        throw new InvalidOperationException("Close the current profile before replacing its owner.");
                    }
                    return;
                }
                PlayerProgressSession candidate = new PlayerProgressSession(
                    _catalog.Registry, _save, profile, _catalog.MaximumEnvelopeBytes);
                try
                {
                    PlayerProgressCommitResult opened = await candidate.OpenAsync(
                        initializeIfMissing, cancellationToken);
                    if (!opened.Success)
                    {
                        throw new InvalidOperationException(
                            $"Progress load rejected: {opened.Status}, {opened.LoadStatus}. " +
                            opened.Preparation?.Error);
                    }
                    // Publish the durable candidate before registering its editors; registration is synchronous.
                    _session = candidate;
                    RegisterEditors(candidate);
                }
                catch
                {
                    await UnregisterAsync();
                    await candidate.CloseAsync();
                    _session = null;
                    throw;
                }
            }
            finally
            {
                _lifecycleGate.Release();
            }
        }

        public async Task<PlayerProgressCommitResult> CommitAsync(PlayerProgressSession session,
            PlayerProgressDraft draft, bool persist, CancellationToken cancellationToken = default)
        {
            using (Operation operation = AcquireOperation(session))
            {
                return await operation.CommitAsync(draft, persist, cancellationToken);
            }
        }

        public async Task<PlayerProgressCommitResult> SaveAsync(CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!CanEditData)
            {
                throw new InvalidOperationException("Progress saving requires an idle, active player session.");
            }
            PlayerProgressSession session = Session;
            using (Operation operation = AcquireOperation(session))
            {
                await CaptureDataAsync(session, cancellationToken);
                return await session.FlushAsync(cancellationToken);
            }
        }

        public Operation AcquireOperation(PlayerProgressSession session)
        {
            if (_reload != null)
            {
                throw new InvalidOperationException("Progress is being reloaded.");
            }
            if (!ReferenceEquals(Session, session))
            {
                throw new InvalidOperationException("The operation belongs to another player session.");
            }
            if (_operationCount++ == 0)
            {
                _operationsDrained = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            }
            return new Operation(this, session);
        }

        private async Task<PlayerProgressCommitResult> CommitCoreAsync(PlayerProgressSession session,
            PlayerProgressDraft draft, bool persist, CancellationToken cancellationToken)
        {
            CapturingData?.Invoke(draft);
            PlayerProgressCommitResult result = await session.CommitAsync(draft, persist, cancellationToken);
            if (result.Status == PlayerProgressCommitStatus.Succeeded)
            {
                NotifyChanged();
            }
            return result;
        }

        private async Task CaptureDataAsync(PlayerProgressSession session, CancellationToken cancellationToken)
        {
            if (CapturingData == null)
            {
                return;
            }
            PlayerProgressDraft draft = session.BeginEdit();
            CapturingData.Invoke(draft);
            PlayerProgressCommitResult result = await session.CommitAsync(draft, false, cancellationToken);
            if (!result.Success)
            {
                throw new InvalidOperationException("Game data capture failed: " + result.Status);
            }
        }

        public async UniTask ShutdownAsync(CancellationToken cancellationToken = default)
        {
            _isStopping = true;
            // Shutdown owns draining. Caller cancellation cannot abandon a committed profile.
            await _lifecycleGate.WaitAsync();
            try
            {
                await UnregisterAsync();
                if (_operationCount != 0)
                {
                    await _operationsDrained.Task;
                }
                if (_reload?.TargetSession != null && !ReferenceEquals(_reload.TargetSession, _session))
                {
                    await _reload.TargetSession.CloseAsync();
                }
                if (_session != null)
                {
                    await _session.CloseAsync();
                }
                _isStopped = true;
                Changed = null;
            }
            finally
            {
                _lifecycleGate.Release();
            }
        }

        private async Task UnregisterAsync()
        {
            while (_registeredCount > 0)
            {
                await _editors.UnregisterAsync(_registered[_registeredCount - 1]);
                _registeredCount--;
            }
            _registered = null;
        }

        internal Task<Reload> PrepareReloadAsync(CancellationToken cancellationToken)
        {
            return PrepareReloadAsync(null, cancellationToken);
        }

        internal async Task<Reload> PrepareReloadAsync(
            PlayerProgressProfile targetProfile, CancellationToken cancellationToken)
        {
            await _lifecycleGate.WaitAsync(cancellationToken);
            try
            {
                PlayerProgressSession session = Session;
                if (_reload != null)
                {
                    throw new InvalidOperationException("A progress reload is already active.");
                }
                if (targetProfile != null &&
                    (targetProfile.StorageKey == session.Profile.StorageKey ||
                     targetProfile.EnvironmentId != session.Profile.EnvironmentId))
                {
                    throw new InvalidOperationException(
                        "Switch requires a different local profile in the current environment.");
                }
                Reload reload = new Reload(session);
                _reload = reload;
                try
                {
                    if (_operationCount != 0)
                    {
                        await _operationsDrained.Task.AsUniTask().AttachExternalCancellation(cancellationToken);
                    }
                    cancellationToken.ThrowIfCancellationRequested();
                    if (targetProfile != null)
                    {
                        // Staged owner is not registered or exposed until old route consumers leave.
                        reload.TargetSession = new PlayerProgressSession(
                            _catalog.Registry, _save, targetProfile, _catalog.MaximumEnvelopeBytes);
                        PlayerProgressCommitResult opened = await reload.TargetSession.OpenAsync(
                            cancellationToken: cancellationToken);
                        if (!opened.Success)
                        {
                            throw new InvalidOperationException(
                                $"Target progress rejected: {opened.Status}, {opened.LoadStatus}. " +
                                opened.Preparation?.Error);
                        }
                    }
                    // Load the last owned durable checkpoint, not uncommitted QA/runtime edits.
                    reload.Candidate = session.DurableCheckpoint.Snapshot;
                    await UnregisterAsync();
                    await CaptureDataAsync(session, cancellationToken);
                    PlayerProgressCommitResult flushed = await session.FlushAsync(cancellationToken);
                    if (!flushed.Success)
                    {
                        throw new InvalidOperationException("Current progress save rejected: " + flushed.Status);
                    }
                    // Preserve the current runtime data before intentionally replacing it.
                    if (targetProfile == null)
                    {
                        await _save.SaveAsync(session.Profile.StorageKey + "-reload-backup",
                            new ReloadBackup(session.DurableCheckpoint), 1, cancellationToken);
                    }
                    cancellationToken.ThrowIfCancellationRequested();
                    if (_isStopping)
                    {
                        throw new OperationCanceledException("Application shutdown interrupted progress loading.");
                    }
                    return reload;
                }
                catch
                {
                    if (reload.TargetSession != null)
                    {
                        await reload.TargetSession.CloseAsync();
                    }
                    _reload = null;
                    if (!_isStopping)
                    {
                        RegisterEditors(session);
                        NotifyChanged();
                    }
                    throw;
                }
            }
            finally
            {
                _lifecycleGate.Release();
            }
        }

        internal async Task<Reload> PrepareCloudReloadAsync(PlayerProgressProfile profile,
            PlayerProgressSnapshot snapshot, PlayerProgressCloudReference reference,
            PlayerProgressSession expectedSession, long expectedRevision, CancellationToken cancellationToken)
        {
            if (profile == null || profile.Kind != PlayerProgressProfileKind.Player)
            {
                throw new ArgumentException("An authenticated progress profile is required.");
            }
            return await PrepareSnapshotReloadAsync(profile, snapshot, reference, expectedSession,
                expectedRevision, cancellationToken);
        }

        internal Task<Reload> PrepareQaReloadAsync(PlayerProgressProfile profile, PlayerProgressSnapshot snapshot,
            CancellationToken cancellationToken)
        {
            if (profile == null || profile.Kind != PlayerProgressProfileKind.QaCopy ||
                profile.EnvironmentId != Session.Profile.EnvironmentId ||
                profile.StorageKey == Session.Profile.StorageKey)
            {
                throw new ArgumentException("A distinct local QA copy in the current environment is required.");
            }
            return PrepareSnapshotReloadAsync(profile, snapshot, null, Session, Session.Revision, cancellationToken);
        }

        private async Task<Reload> PrepareSnapshotReloadAsync(PlayerProgressProfile profile,
            PlayerProgressSnapshot snapshot, PlayerProgressCloudReference reference,
            PlayerProgressSession expectedSession, long expectedRevision, CancellationToken cancellationToken)
        {
            PlayerProgressPreparationResult prepared = Session.PrepareImport(snapshot, cancellationToken);
            if (!prepared.Success)
            {
                throw new InvalidOperationException("Cloud progress is incompatible with this game.");
            }
            await _lifecycleGate.WaitAsync(cancellationToken);
            try
            {
                PlayerProgressSession current = Session;
                if (_reload != null || !ReferenceEquals(current, expectedSession))
                {
                    throw new InvalidOperationException("Progress changed after the load decision.");
                }
                Reload reload = new Reload(current);
                _reload = reload;
                try
                {
                    if (_operationCount != 0)
                    {
                        await _operationsDrained.Task.AsUniTask().AttachExternalCancellation(cancellationToken);
                    }
                    if (current.Revision != expectedRevision)
                    {
                        throw new InvalidOperationException("Progress changed after the load decision.");
                    }
                    await UnregisterAsync();
                    await CaptureDataAsync(current, cancellationToken);
                    PlayerProgressCommitResult flushed = await current.FlushAsync(cancellationToken);
                    if (!flushed.Success)
                    {
                        throw new InvalidOperationException("Local backup could not be saved.");
                    }
                    await BackupAsync(current, cancellationToken);
                    if (current.Profile.StorageKey == profile.StorageKey)
                    {
                        reload.TargetSession = current;
                    }
                    else
                    {
                        reload.TargetSession = new PlayerProgressSession(
                            _catalog.Registry, _save, profile, _catalog.MaximumEnvelopeBytes);
                        PlayerProgressCommitResult opened = await reload.TargetSession.OpenAsync(
                            cancellationToken: cancellationToken);
                        if (!opened.Success && opened.Status != PlayerProgressCommitStatus.NotFound)
                        {
                            throw new InvalidOperationException("Existing account progress could not be opened.");
                        }
                        if (opened.Success)
                        {
                            await BackupAsync(reload.TargetSession, cancellationToken);
                        }
                    }
                    if (reload.TargetSession.DurableCheckpoint?.PendingUpload != null)
                    {
                        throw new InvalidOperationException("An unresolved cloud write prevents replacing this profile.");
                    }
                    reload.Candidate = snapshot;
                    reload.CloudReference = reference;
                    reload.IsCloudImport = true;
                    return reload;
                }
                catch
                {
                    if (reload.TargetSession != null && !ReferenceEquals(reload.TargetSession, current))
                    {
                        await reload.TargetSession.CloseAsync();
                    }
                    _reload = null;
                    RegisterEditors(current);
                    throw;
                }
            }
            finally
            {
                _lifecycleGate.Release();
            }
        }

        private Task BackupAsync(PlayerProgressSession session, CancellationToken cancellationToken)
        {
            return _save.SaveAsync(session.Profile.StorageKey + "-backup-" + Guid.NewGuid().ToString("N"),
                new ReloadBackup(session.DurableCheckpoint), 1, cancellationToken);
        }

        internal async Task ReplaceSessionAsync(Reload reload, CancellationToken cancellationToken)
        {
            await _lifecycleGate.WaitAsync(cancellationToken);
            try
            {
                RequireReload(reload);
                cancellationToken.ThrowIfCancellationRequested();
                if (_isStopping)
                {
                    throw new OperationCanceledException("Application is stopping.");
                }
                if (reload.IsReopened)
                {
                    return;
                }
                if (reload.IsCloudImport)
                {
                    if (!reload.IsImportDurable)
                    {
                        PlayerProgressCommitResult imported;
                        if (reload.TargetSession.Profile.Kind == PlayerProgressProfileKind.QaCopy)
                        {
                            // QA is a new local checkpoint, not an authenticated cloud import.
                            PlayerProgressCommitResult opened = await reload.TargetSession.OpenAsync(
                                initializeIfMissing: true, cancellationToken: cancellationToken);
                            if (!opened.Success)
                            {
                                throw new InvalidOperationException("QA local profile could not be opened.");
                            }
                            PlayerProgressDraft draft = reload.TargetSession.BeginEdit();
                            draft.ReplaceWith(reload.Candidate);
                            imported = await reload.TargetSession.CommitAsync(draft, true, cancellationToken);
                        }
                        else
                        {
                            imported = await reload.TargetSession.ImportAsync(
                                reload.Candidate, reload.CloudReference, cancellationToken);
                        }
                        if (!imported.Success)
                        {
                            throw new InvalidOperationException("Cloud progress import rejected: " + imported.Status);
                        }
                        reload.IsImportDurable = true;
                    }
                    await RememberSelectionAsync(reload.TargetSession.Profile);
                    if (!ReferenceEquals(reload.Original, reload.TargetSession))
                    {
                        await reload.Original.CloseAsync();
                    }
                    reload.IsReplaced = true;
                    _session = reload.TargetSession;
                    RegisterEditors(_session);
                    RestoringData?.Invoke(_session);
                    reload.IsReopened = true;
                    return;
                }
                if (reload.TargetSession != null)
                {
                    // Never copy B into A's journal. A is durable before this destructive handoff.
                    await RememberSelectionAsync(reload.TargetSession.Profile);
                    await reload.Original.CloseAsync();
                    reload.IsReplaced = true;
                    _session = reload.TargetSession;
                    RegisterEditors(_session);
                    RestoringData?.Invoke(_session);
                    reload.IsReopened = true;
                    return;
                }
                if (!reload.IsReplaced)
                {
                    PlayerProgressDraft draft = reload.Original.BeginEdit();
                    draft.ReplaceWith(new PlayerProgressSnapshot(
                        Guid.NewGuid().ToString("N"), reload.Candidate.Sections));
                    PlayerProgressCommitResult result = await reload.Original.CommitAsync(draft, true,
                        cancellationToken);
                    if (!result.Success)
                    {
                        throw new InvalidOperationException("Saved progress was rejected: " + result.Status);
                    }
                    reload.IsReplaced = true;
                }
                // Once the replacement is durable, complete the local handoff despite late caller cancellation.
                await reload.Original.CloseAsync();
                PlayerProgressSession next = new PlayerProgressSession(_catalog.Registry, _save,
                    reload.Original.Profile, _catalog.MaximumEnvelopeBytes);
                _session = next;
                try
                {
                    PlayerProgressCommitResult opened = await next.OpenAsync();
                    if (!opened.Success)
                    {
                        throw new InvalidOperationException("Progress reopen rejected: " + opened.Status);
                    }
                    RegisterEditors(next);
                    RestoringData?.Invoke(_session);
                    reload.IsReopened = true;
                }
                catch
                {
                    await UnregisterAsync();
                    await next.CloseAsync();
                    throw;
                }
            }
            finally
            {
                _lifecycleGate.Release();
            }
        }

        internal async Task CancelReloadAsync(Reload reload)
        {
            await _lifecycleGate.WaitAsync();
            try
            {
                RequireReload(reload);
                if (reload.IsReplaced || reload.IsImportDurable)
                {
                    throw new InvalidOperationException("A durable replacement must finish recovery, not resume old data.");
                }
                if (reload.TargetSession != null && !ReferenceEquals(reload.TargetSession, reload.Original))
                {
                    await reload.TargetSession.CloseAsync();
                }
                _reload = null;
                if (!_isStopping)
                {
                    RegisterEditors(_session);
                    NotifyChanged();
                }
            }
            finally
            {
                _lifecycleGate.Release();
            }
        }

        internal void CompleteReload(Reload reload)
        {
            RequireReload(reload);
            if (!reload.IsReopened)
            {
                throw new InvalidOperationException("The replacement session is not open.");
            }
            _reload = null;
            NotifyChanged();
        }

        private void RequireReload(Reload reload)
        {
            if (reload == null || !ReferenceEquals(_reload, reload))
            {
                throw new InvalidOperationException("Expired or foreign progress reload.");
            }
        }

        private void RegisterEditors(PlayerProgressSession session)
        {
            if (_editors == null)
            {
                return;
            }
            if (_registered == null)
            {
                _registered = _catalog.CreateEditors(this, session);
            }
            while (_registeredCount < _registered.Length)
            {
                _editors.Register(_registered[_registeredCount]);
                _registeredCount++;
            }
        }

        internal sealed class Reload
        {
            internal Reload(PlayerProgressSession original)
            {
                Original = original;
            }
            internal PlayerProgressSession Original { get; }
            internal PlayerProgressSession TargetSession { get; set; }
            internal PlayerProgressSnapshot Candidate { get; set; }
            internal bool IsCloudImport { get; set; }
            internal bool IsImportDurable { get; set; }
            internal PlayerProgressCloudReference CloudReference { get; set; }
            internal bool IsReplaced { get; set; }
            internal bool IsReopened { get; set; }
        }

        [Serializable]
        private sealed class ReloadBackup
        {
            public string SnapshotId;
            public long Revision;
            public ReloadBackupSection[] Sections;

            internal ReloadBackup(PlayerProgressCheckpoint checkpoint)
            {
                SnapshotId = checkpoint.Snapshot.Id;
                Revision = checkpoint.Revision;
                Sections = new ReloadBackupSection[checkpoint.Snapshot.Sections.Count];
                for (int index = 0; index < Sections.Length; index++)
                {
                    PlayerProgressSection section = checkpoint.Snapshot.Sections[index];
                    Sections[index] = new ReloadBackupSection
                    {
                        Id = section.Id,
                        SchemaVersion = section.SchemaVersion,
                        Payload = Convert.ToBase64String(section.CopyPayload())
                    };
                }
            }
        }

        [Serializable]
        private sealed class ReloadBackupSection
        {
            public string Id;
            public int SchemaVersion;
            public string Payload;
        }

        // Captured operations drain before the profile closes, without holding the mutation gate during provider I/O.
        internal sealed class Operation : IDisposable
        {
            private GamePlayerProgressService _owner;

            internal Operation(GamePlayerProgressService owner, PlayerProgressSession session)
            {
                _owner = owner;
                Session = session;
            }

            internal PlayerProgressSession Session { get; }

            internal void RequireActive(PlayerProgressSession session)
            {
                if (_owner == null || !ReferenceEquals(Session, session))
                {
                    throw new InvalidOperationException("Expired or foreign progress operation.");
                }
            }

            internal Task<PlayerProgressCommitResult> CommitAsync(PlayerProgressDraft draft, bool persist,
                CancellationToken cancellationToken = default)
            {
                RequireActive(Session);
                return _owner.CommitCoreAsync(Session, draft, persist, cancellationToken);
            }

            public void Dispose()
            {
                GamePlayerProgressService owner = _owner;
                if (owner == null)
                {
                    return;
                }
                _owner = null;
                if (--owner._operationCount == 0)
                {
                    owner._operationsDrained.TrySetResult(true);
                }
            }
        }

        private void NotifyChanged()
        {
            // Draining commits are valid, but old views must not start new reads during reload/shutdown.
            // Recovery or the completed new session publishes one refresh when access becomes available.
            if (_isStopping || _reload != null)
            {
                return;
            }
            Delegate[] handlers = Changed?.GetInvocationList();
            if (handlers == null)
            {
                return;
            }
            foreach (Delegate handler in handlers)
            {
                try
                {
                    ((Action)handler)();
                }
                catch (Exception exception)
                {
                    System.Diagnostics.Trace.TraceError("Progress observer failed: " + exception);
                }
            }
        }
    }
}
