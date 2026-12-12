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
    internal sealed partial class GameSettingsPersistence :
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

        // Going to background skips the remaining debounce: Unity stops the player loop while paused, so a
        // pending delay would not finish until resume. The file write runs on the thread pool and can complete
        // before the OS suspends the process; continuations that need the main thread finish on resume.

        internal DebugDataCapabilities DebugCapabilities => !_disposed && !_debugStopped && LastLoadStatus.HasValue
            && (_profile == null || _profile.CanEdit)
            ? DebugDataCapabilities.Apply | (CanWrite ? DebugDataCapabilities.Save : DebugDataCapabilities.ReadOnly)
            : DebugDataCapabilities.ReadOnly;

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

        private static string RequireKey(string key)
        {
            SaveKeyValidator.Validate(key);
            return key;
        }
    }
}
