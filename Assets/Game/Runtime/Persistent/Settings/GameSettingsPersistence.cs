using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Game.Debugging;
using Game.Settings;
using UnityArchitect.Platforms.Unity.Lifecycle;
using UnityArchitect.Platforms.Unity.Scene;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.Save;

namespace Game.Persistent
{
    internal sealed class GameSettingsPersistence :
        IGameSettingsPersistence,
        ISceneServiceLifetime,
        IDisposable
    {
        private readonly TimeSpan _saveDebounce;

        private readonly object _stateGate = new object();
        private readonly SemaphoreSlim _operationGate =
            new SemaphoreSlim(1, 1);
        private readonly CancellationTokenSource _shutdownSource =
            new CancellationTokenSource();
        private readonly CancellationTokenSource _debounceStopSource = new CancellationTokenSource();
        private readonly GameSettings _settings;
        private readonly IVersionedSaveService _saveService;
        private readonly ILogService _logging;
        private readonly DebugDataEditorRegistry _debugRegistry;
        private readonly GameSettingsProgressSynchronizer _profile;
        private readonly IUnityLifecycle _lifecycle;
        private IDebugDataEditor _debugEditor;
        private long _debugRevision;
        private bool _debugStopped;

        private bool _debounceRequested;
        private bool _debounceWorkerRunning;
        private Task _debounceWorker = Task.CompletedTask;
        private Task _shutdownTask;
        private bool _disposeRequested;
        private TaskCompletionSource<bool> _operationsDrained;
        private int _operationCount;
        private bool _stopping;
        private GameSettingsPersistenceState _state;
        private VersionedSaveLoadStatus? _lastLoadStatus;
        private DateTimeOffset? _lastSavedAtUtc;
        private string _lastError = string.Empty;
        private string _key;
        private int _revision;
        private bool _dirty;
        private bool _suppressChanges;
        private bool _initialized;
        private bool _disposed;

        public event Action Changed;

        public string SaveKey
        {
            get { lock (_stateGate) { return _key; } }
        }

        public GameSettingsPersistenceState State
        {
            get { lock (_stateGate) { return _state; } }
        }

        public VersionedSaveLoadStatus? LastLoadStatus
        {
            get { lock (_stateGate) { return _lastLoadStatus; } }
        }

        public bool IsDirty
        {
            get { lock (_stateGate) { return _dirty; } }
        }

        public bool CanWrite => State == GameSettingsPersistenceState.Ready;

        public DateTimeOffset? LastSavedAtUtc
        {
            get { lock (_stateGate) { return _lastSavedAtUtc; } }
        }

        public string LastError
        {
            get { lock (_stateGate) { return _lastError; } }
        }

        public GameSettingsPersistence(
            GameSettings settings,
            IVersionedSaveService saveService,
            ILogService logging,
            DebugDataEditorRegistry debugRegistry = null,
            GameSettingsProgressSynchronizer profile = null,
            GameSettingsPersistenceConfig config = null,
            IUnityLifecycle lifecycle = null)
        {
            _saveDebounce = (config ?? new GameSettingsPersistenceConfig()).SaveDebounce;
            _settings = settings
                ?? throw new ArgumentNullException(nameof(settings));
            _saveService = saveService
                ?? throw new ArgumentNullException(nameof(saveService));
            _logging = logging
                ?.ForSource("Settings")
                ?? throw new ArgumentNullException(nameof(logging));
            _debugRegistry = debugRegistry;
            _profile = profile;
            _lifecycle = lifecycle;
        }

        public UniTask InitializeAsync(
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            ThrowIfStopping();

            if (_initialized)
            {
                return UniTask.CompletedTask;
            }

            _settings.Changed += OnSettingsChanged;
            if (_lifecycle != null)
            {
                _lifecycle.PauseChanged += OnPauseChanged;
            }
            _initialized = true;
            return UniTask.CompletedTask;
        }

        public async Task<VersionedSaveLoadStatus> LoadAsync(
            string key,
            CancellationToken cancellationToken = default)
        {
            key = RequireKey(key);
            ThrowIfDisposed();

            using (Operation operationSource = AcquireOperation(cancellationToken))
            {
                await _operationGate.WaitAsync(operationSource.Token);

                try
                {
                    ThrowIfDisposed();
                    ValidateOrAssignKey(key);
                    CancelDebounce();

                    if (_profile != null && _profile.TryRestore())
                    {
                        lock (_stateGate)
                        {
                            _lastLoadStatus = VersionedSaveLoadStatus.Succeeded;
                            _state = GameSettingsPersistenceState.Ready;
                            _dirty = false;
                            _lastError = string.Empty;
                        }
                        RegisterDebugData();
                        NotifyChanged();
                        return VersionedSaveLoadStatus.Succeeded;
                    }

                    lock (_stateGate)
                    {
                        if (_lastLoadStatus.HasValue)
                        {
                            return _lastLoadStatus.Value;
                        }

                        _suppressChanges = true;
                        _lastError = string.Empty;
                    }

                    VersionedSaveLoadResult<GameSettingsData> result;

                    try
                    {
                        result = await _saveService
                            .TryLoadAsync<GameSettingsData>(
                                key,
                                GameSettingsSaveSchema.CurrentVersion,
                                operationSource.Token);
                    }
                    catch (OperationCanceledException)
                    {
                        throw;
                    }
                    catch (Exception exception)
                    {
                        lock (_stateGate)
                        {
                            _state = GameSettingsPersistenceState.Failed;
                            _lastError = exception.ToString();
                        }

                        NotifyChanged();

                        throw;
                    }

                    ApplyLoadResult(result);
                    if (_profile != null && !CanWrite)
                    {
                        _profile.BlockCapture("Game settings require a compatible schema before saving game data.");
                    }
                    if (_profile != null && CanWrite)
                    {
                        _profile.Activate();
                        await _profile.SaveAsync(operationSource.Token);
                    }

                    lock (_stateGate)
                    {
                        _lastLoadStatus = result.Status;
                        _suppressChanges = false;

                        if (result.WasMigrated &&
                            _state == GameSettingsPersistenceState.Ready)
                        {
                            _dirty = true;
                            _revision++;
                        }
                    }

                    if (result.WasMigrated && CanWrite)
                    {
                        ScheduleSave();
                    }

                    NotifyChanged();

                    RegisterDebugData();
                    return result.Status;
                }
                finally
                {
                    lock (_stateGate)
                    {
                        _suppressChanges = false;
                    }

                    _operationGate.Release();
                }
            }
        }

        public Task SaveNowAsync(CancellationToken cancellationToken = default)
        {
            Operation operation = AcquireOperation(cancellationToken);
            try
            {
                lock (_stateGate)
                {
                    if (_state != GameSettingsPersistenceState.Ready)
                    {
                        throw new InvalidOperationException("Settings cannot be saved before a writable load state has been established.");
                    }

                    _dirty = true;
                    _revision++;
                }

                NotifyChanged();
                CancelDebounce();
                return FlushOwnedAsync(operation);
            }
            catch
            {
                operation.Dispose();
                throw;
            }
        }

        public async Task FlushAsync(CancellationToken cancellationToken = default)
        {
            Operation operation = AcquireOperation(cancellationToken);
            CancelDebounce();
            await FlushOwnedAsync(operation);
        }

        private async Task FlushOwnedAsync(Operation operation)
        {
            using (operation)
            {
                await _operationGate.WaitAsync(operation.Token);
                try
                {
                    await FlushCoreAsync(operation.Token);
                }
                finally
                {
                    _operationGate.Release();
                }
            }
        }

        public UniTask ShutdownAsync(CancellationToken cancellationToken = default)
        {
            TaskCompletionSource<bool> completion;
            Task worker;
            Task drain;
            lock (_stateGate)
            {
                if (_shutdownTask != null && (!_shutdownTask.IsFaulted || _disposeRequested))
                {
                    return _shutdownTask.AsUniTask();
                }
                if (_disposed)
                {
                    return UniTask.CompletedTask;
                }

                _stopping = true;
                _debugStopped = true;
                _debounceRequested = false;
                completion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                _shutdownTask = completion.Task;
                worker = _debounceWorker;
                drain = _operationCount == 0 ? Task.CompletedTask : _operationsDrained.Task;
            }

            _ = CompleteShutdownAsync(worker, drain, completion);
            return completion.Task.AsUniTask();
        }

        private async Task CompleteShutdownAsync(Task worker, Task drain, TaskCompletionSource<bool> completion)
        {
            List<Exception> failures = new List<Exception>();
            try
            {
                StopObserving();
            }
            catch (Exception exception)
            {
                failures.Add(exception);
            }

            try
            {
                _debounceStopSource.Cancel();
            }
            catch (Exception exception)
            {
                failures.Add(exception);
            }

            IDebugDataEditor editor = _debugEditor;
            _debugEditor = null;
            if (editor != null)
            {
                try
                {
                    await _debugRegistry.UnregisterAsync(editor);
                }
                catch (Exception exception)
                {
                    failures.Add(exception);
                }
            }

            try
            {
                await worker;
            }
            catch (Exception exception)
            {
                failures.Add(exception);
            }

            await drain;
            try
            {
                // The final flush belongs to shutdown, not the caller waiting for it.
                await _operationGate.WaitAsync();
                try
                {
                    await FlushCoreAsync(CancellationToken.None);
                }
                finally
                {
                    _operationGate.Release();
                }
            }
            catch (Exception exception)
            {
                failures.Add(exception);
            }

            if (failures.Count == 0)
            {
                completion.TrySetResult(true);
            }
            else if (failures.Count == 1)
            {
                completion.TrySetException(failures[0]);
            }
            else
            {
                completion.TrySetException(new AggregateException("Settings shutdown failed.", failures));
            }
        }

        private void StopObserving()
        {
            if (!_initialized)
            {
                return;
            }

            _initialized = false;
            _settings.Changed -= OnSettingsChanged;
            if (_lifecycle != null)
            {
                _lifecycle.PauseChanged -= OnPauseChanged;
            }
        }

        private void ApplyLoadResult(
            VersionedSaveLoadResult<GameSettingsData> result)
        {
            lock (_stateGate)
            {
                _lastError = result.Error ?? string.Empty;
            }

            switch (result.Status)
            {
                case VersionedSaveLoadStatus.Succeeded:
                    if (result.Value == null)
                    {
                        throw new InvalidOperationException(
                            "Settings load succeeded without a value.");
                    }

                    _settings.Apply(result.Value);
                    SetState(GameSettingsPersistenceState.Ready);
                    return;

                case VersionedSaveLoadStatus.NotFound:
                    _settings.ApplyDefaults();
                    SetState(GameSettingsPersistenceState.Ready);
                    return;

                case VersionedSaveLoadStatus.Corrupted:
                    _logging.Warning(
                        "Settings save is corrupted; using defaults. " +
                        "It will only be replaced after settings change.");
                    _settings.ApplyDefaults();
                    SetState(GameSettingsPersistenceState.Ready);
                    return;

                case VersionedSaveLoadStatus.NewerSchema:
                    _logging.Warning(
                        $"Settings use newer schema " +
                        $"{result.StoredSchemaVersion}; persistence is " +
                        "read-only for this session.");
                    _settings.ApplyDefaults();
                    SetState(
                        GameSettingsPersistenceState.ReadOnlyNewerSchema);
                    return;

                case VersionedSaveLoadStatus.MigrationMissing:
                    _logging.Warning(
                        $"Settings cannot migrate from schema " +
                        $"{result.StoredSchemaVersion} to " +
                        $"{result.TargetSchemaVersion}; persistence is " +
                        "read-only for this session.");
                    _settings.ApplyDefaults();
                    SetState(
                        GameSettingsPersistenceState.ReadOnlyMigrationMissing);
                    return;

                default:
                    throw new InvalidOperationException(
                        $"Unsupported settings load status '{result.Status}'.");
            }
        }

        private async Task FlushCoreAsync(
            CancellationToken cancellationToken)
        {
            string key;
            int revision;
            GameSettingsData data;

            lock (_stateGate)
            {
                if (_state != GameSettingsPersistenceState.Ready ||
                    !_dirty ||
                    string.IsNullOrEmpty(_key))
                {
                    return;
                }

                key = _key;
                revision = _revision;
                data = _settings.CreateData();
            }

            try
            {
                if (_profile != null)
                {
                    await _profile.SaveAsync(cancellationToken);
                }
                else
                {
                    await _saveService.SaveAsync(
                        key,
                        data,
                        GameSettingsSaveSchema.CurrentVersion,
                        cancellationToken);
                }

                lock (_stateGate)
                {
                    if (_revision == revision)
                    {
                        _dirty = false;
                    }

                    _lastSavedAtUtc = DateTimeOffset.UtcNow;
                    _lastError = string.Empty;
                }

                NotifyChanged();
            }
            catch (Exception exception)
            {
                lock (_stateGate)
                {
                    _lastError = exception.ToString();
                }

                NotifyChanged();

                throw;
            }
        }

        private void OnSettingsChanged()
        {
            _debugRevision++;
            if (_stopping || _disposed)
            {
                return;
            }
            if (_profile?.IsApplying == true)
            {
                CancelDebounce();
                lock (_stateGate)
                {
                    _dirty = false;
                    _revision++;
                }
                return;
            }
            lock (_stateGate)
            {
                if (_suppressChanges ||
                    _state != GameSettingsPersistenceState.Ready)
                {
                    return;
                }

                _dirty = true;
                _revision++;
            }

            NotifyChanged();
            ScheduleSave();
        }

        // Going to background skips the remaining debounce: Unity stops the player loop while paused, so a
        // pending delay would not finish until resume. The file write runs on the thread pool and can complete
        // before the OS suspends the process; continuations that need the main thread finish on resume.
        private void OnPauseChanged(bool paused)
        {
            if (!paused || _disposed || _stopping)
            {
                return;
            }

            lock (_stateGate)
            {
                if (!_dirty || _state != GameSettingsPersistenceState.Ready)
                {
                    return;
                }
            }

            FlushOnBackgroundAsync().Forget();
        }

        private async UniTaskVoid FlushOnBackgroundAsync()
        {
            try
            {
                await FlushAsync(_shutdownSource.Token);
            }
            catch (OperationCanceledException)
            {
            }
            catch (ObjectDisposedException)
            {
            }
            catch (InvalidOperationException) when (_stopping)
            {
            }
            catch (Exception exception)
            {
                _logging.Warning("Settings save on background failed.", exception);
            }
        }

        internal DebugDataCapabilities DebugCapabilities => !_disposed && !_debugStopped && LastLoadStatus.HasValue
            && (_profile == null || _profile.CanEdit)
            ? DebugDataCapabilities.Apply | (CanWrite ? DebugDataCapabilities.Save : DebugDataCapabilities.ReadOnly)
            : DebugDataCapabilities.ReadOnly;

        private void RegisterDebugData()
        {
            if (_debugRegistry == null || _debugEditor != null || _debugStopped || _stopping)
            {
                return;
            }
            IDebugDataEditor editor = new RuntimeDebugDataEditor<GameSettingsData>(
                SaveKey, ReadDebugDataAsync, WriteDebugDataAsync, () => DebugCapabilities);
            _debugRegistry.Register(editor);
            _debugEditor = editor;
        }

        internal async Task<DebugDataSnapshot> ReadDebugDataAsync(CancellationToken cancellationToken)
        {
            using (Operation operation = AcquireOperation(cancellationToken))
            {
                await _operationGate.WaitAsync(operation.Token);
                try
                {
                    operation.Token.ThrowIfCancellationRequested();
                    ThrowIfDisposed();
                    return CreateDebugSnapshot();
                }
                finally
                {
                    _operationGate.Release();
                }
            }
        }

        internal async Task<DebugDataApplyResult> WriteDebugDataAsync(
            DebugDataSnapshot baseline, GameSettingsData data, bool persist, CancellationToken cancellationToken)
        {
            using (Operation operation = AcquireOperation(cancellationToken))
            {
                await _operationGate.WaitAsync(operation.Token);
                try
                {
                    operation.Token.ThrowIfCancellationRequested();
                    ThrowIfDisposed();
                    DebugDataCapabilities required = DebugDataCapabilities.Apply |
                        (persist ? DebugDataCapabilities.Save : DebugDataCapabilities.ReadOnly);
                    if ((DebugCapabilities & required) != required)
                    {
                        throw new InvalidOperationException("Settings are not ready for this operation.");
                    }
                    baseline.RequireCurrent(CreateDebugSnapshot());
                    if (data == null)
                    {
                        throw new ArgumentNullException(nameof(data));
                    }
                    ValidateDebugVolume(data.MasterVolume);
                    ValidateDebugVolume(data.MusicVolume);
                    ValidateDebugVolume(data.SoundVolume);
                    GameSettingsValueValidator.NormalizeLanguageCode(data.LanguageCode);
                    GameSettingsValueValidator.NormalizeQualityPresetId(data.QualityPresetId);
                    operation.Token.ThrowIfCancellationRequested();
                    // Synchronous validation + publication on the owning Unity thread; no await gap.
                    _settings.Apply(data);
                    _debugRevision++;
                    if (persist)
                    {
                        CancelDebounce();
                        lock (_stateGate)
                        {
                            _dirty = true;
                            _revision++;
                        }
                        try
                        {
                            // Already owns the gate: never call SaveNowAsync / FlushAsync recursively.
                            await FlushCoreAsync(operation.Token);
                        }
                        catch (Exception exception)
                        {
                            return new DebugDataApplyResult(
                                CreateDebugSnapshot(), true, true, null, exception.Message);
                        }
                    }
                    return DebugDataApplyResult.Applied(CreateDebugSnapshot(), persist);
                }
                finally
                {
                    _operationGate.Release();
                }
            }
        }

        private DebugDataSnapshot CreateDebugSnapshot()
        {
            return new DebugDataSnapshot(this, _debugRevision, new DebugDataDocument(_settings.CreateData()),
                _profile?.Context ?? this, _profile == null ? "Application settings" : "Active player settings");
        }

        private static void ValidateDebugVolume(float value)
        {
            if (GameSettingsValueValidator.NormalizeVolume(value) != value)
            {
                throw new ArgumentException("Volume must be between 0 and 1.");
            }
        }

        private void NotifyChanged()
        {
            Action changed = Changed;
            if (changed == null)
            {
                return;
            }

            Delegate[] handlers = changed.GetInvocationList();
            for (int index = 0; index < handlers.Length; index++)
            {
                try
                {
                    ((Action)handlers[index])();
                }
                catch (Exception exception)
                {
                    _logging.Warning(
                        "A settings persistence change handler failed.",
                        exception);
                }
            }
        }

        private void ScheduleSave()
        {
            TaskCompletionSource<bool> completion;
            lock (_stateGate)
            {
                if (_stopping || _disposed)
                {
                    return;
                }

                _debounceRequested = true;
                if (_debounceWorkerRunning)
                {
                    return;
                }

                _debounceWorkerRunning = true;
                completion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                _debounceWorker = completion.Task;
            }

            _ = SaveAfterDelayAsync(completion);
        }

        private async Task SaveAfterDelayAsync(TaskCompletionSource<bool> completion)
        {
            try
            {
                while (true)
                {
                    int revision;
                    lock (_stateGate)
                    {
                        if (!_debounceRequested || _stopping || _disposed)
                        {
                            return;
                        }

                        _debounceRequested = false;
                        revision = _revision;
                    }

                    await Task.Yield();
                    await Task.Delay(_saveDebounce, _debounceStopSource.Token);

                    Operation operation;
                    lock (_stateGate)
                    {
                        if (_stopping || _disposed)
                        {
                            return;
                        }
                        if (_debounceRequested || _revision != revision)
                        {
                            if (_dirty)
                            {
                                _debounceRequested = true;
                            }
                            continue;
                        }
                        if (!_dirty)
                        {
                            continue;
                        }
                        operation = AcquireOperation(CancellationToken.None);
                    }

                    await FlushOwnedAsync(operation);
                }
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception exception)
            {
                _logging.Error("Scheduled settings save failed.", exception);
            }
            finally
            {
                bool restart;
                lock (_stateGate)
                {
                    _debounceWorkerRunning = false;
                    restart = _debounceRequested && !_stopping && !_disposed;
                    completion.TrySetResult(true);
                }

                if (restart)
                {
                    ScheduleSave();
                }
            }
        }

        private void ValidateOrAssignKey(string key)
        {
            lock (_stateGate)
            {
                if (_key == null)
                {
                    _key = key;
                    return;
                }

                if (!string.Equals(_key, key, StringComparison.Ordinal))
                {
                    throw new InvalidOperationException(
                        $"Settings persistence already owns key '{_key}' " +
                        $"and cannot load '{key}'.");
                }
            }
        }

        private void SetState(GameSettingsPersistenceState state)
        {
            lock (_stateGate)
            {
                _state = state;
                _dirty = false;
            }
        }

        private Operation AcquireOperation(CancellationToken cancellationToken)
        {
            lock (_stateGate)
            {
                ThrowIfStopping();
                cancellationToken.ThrowIfCancellationRequested();
                CancellationTokenSource linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _shutdownSource.Token);
                if (_operationCount++ == 0)
                {
                    _operationsDrained = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                }

                return new Operation(this, linked);
            }
        }

        private sealed class Operation : IDisposable
        {
            private GameSettingsPersistence _owner;
            private readonly CancellationTokenSource _source;

            public Operation(GameSettingsPersistence owner, CancellationTokenSource source)
            {
                _owner = owner;
                _source = source;
            }

            public CancellationToken Token => _source.Token;

            public void Dispose()
            {
                GameSettingsPersistence owner = Interlocked.Exchange(ref _owner, null);
                if (owner == null)
                {
                    return;
                }

                try
                {
                    _source.Dispose();
                }
                finally
                {
                    lock (owner._stateGate)
                    {
                        if (--owner._operationCount == 0)
                        {
                            owner._operationsDrained.TrySetResult(true);
                        }
                    }
                }
            }
        }

        private void CancelDebounce()
        {
            lock (_stateGate)
            {
                CancelDebounceLocked();
            }
        }

        private void CancelDebounceLocked()
        {
            _debounceRequested = false;
        }

        private static string RequireKey(string key)
        {
            SaveKeyValidator.Validate(key);
            return key;
        }

        private void ThrowIfStopping()
        {
            ThrowIfDisposed();
            if (_stopping)
            {
                throw new InvalidOperationException("Settings persistence is shutting down.");
            }
        }

        private void ThrowIfDisposed()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(
                    nameof(GameSettingsPersistence));
            }
        }

        public void Dispose()
        {
            Task shutdown;
            Task worker;
            Task drain;
            TaskCompletionSource<bool> completion = null;
            lock (_stateGate)
            {
                if (_disposeRequested)
                {
                    return;
                }

                _disposeRequested = true;
                _stopping = true;
                _debugStopped = true;
                _debounceRequested = false;
                shutdown = _shutdownTask;
                worker = _debounceWorker;
                drain = _operationCount == 0 ? Task.CompletedTask : _operationsDrained.Task;

                if (shutdown == null)
                {
                    _disposed = true;
                    completion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                    _shutdownTask = completion.Task;
                }
            }

            _ = DisposeCoreAsync(shutdown, worker, drain, completion);
        }

        private async Task DisposeCoreAsync(Task shutdown, Task worker, Task drain, TaskCompletionSource<bool> completion)
        {
            List<Exception> failures = new List<Exception>();
            if (shutdown != null)
            {
                try
                {
                    await shutdown;
                }
                catch (Exception exception)
                {
                    failures.Add(exception);
                }
            }
            else
            {
                TryCleanup(StopObserving, failures);
                TryCleanup(_debounceStopSource.Cancel, failures);
                TryCleanup(_shutdownSource.Cancel, failures);

                IDebugDataEditor editor = _debugEditor;
                _debugEditor = null;
                if (editor != null)
                {
                    try
                    {
                        await _debugRegistry.UnregisterAsync(editor);
                    }
                    catch (Exception exception)
                    {
                        failures.Add(exception);
                    }
                }

                try
                {
                    await worker;
                    await drain;
                }
                catch (Exception exception)
                {
                    failures.Add(exception);
                    await drain;
                }
            }

            _disposed = true;
            TryCleanup(_debounceStopSource.Dispose, failures);
            TryCleanup(_shutdownSource.Dispose, failures);
            TryCleanup(_operationGate.Dispose, failures);
            Changed = null;

            if (failures.Count != 0)
            {
                AggregateException failure = new AggregateException("Settings disposal failed.", failures);
                _logging.Warning("Settings disposal failed.", failure);
                completion?.TrySetException(failure);
            }
            else
            {
                completion?.TrySetResult(true);
            }
        }

        private static void TryCleanup(Action action, List<Exception> failures)
        {
            try
            {
                action();
            }
            catch (Exception exception)
            {
                failures.Add(exception);
            }
        }
    }
}
