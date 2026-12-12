using System;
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
    internal sealed partial class GameSettingsPersistence
    {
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
                    return await LoadCoreAsync(key, operationSource.Token);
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

        private async Task<VersionedSaveLoadStatus> LoadCoreAsync(string key, CancellationToken cancellationToken)
        {
            ThrowIfDisposed();
            ValidateOrAssignKey(key);
            CancelDebounce();

            if (_profile != null && _profile.TryRestore())
            {
                return CompleteLoadFromProfile();
            }

            if (TryBeginStoredLoad(out VersionedSaveLoadStatus cachedStatus))
            {
                return cachedStatus;
            }

            VersionedSaveLoadResult<GameSettingsData> result = await ReadStoredSettingsAsync(key, cancellationToken);
            ApplyLoadResult(result);
            await ActivateProfileAsync(cancellationToken);
            CommitLoad(result);
            NotifyChanged();
            RegisterDebugData();
            return result.Status;
        }

        /// <summary>The profile already restored the settings, so no stored read is needed.</summary>
        private VersionedSaveLoadStatus CompleteLoadFromProfile()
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

        /// <summary>Returns true with the earlier status when a load already completed; otherwise starts one.</summary>
        private bool TryBeginStoredLoad(out VersionedSaveLoadStatus cachedStatus)
        {
            lock (_stateGate)
            {
                if (_lastLoadStatus.HasValue)
                {
                    cachedStatus = _lastLoadStatus.Value;
                    return true;
                }

                _suppressChanges = true;
                _lastError = string.Empty;
            }

            cachedStatus = default;
            return false;
        }

        private async Task<VersionedSaveLoadResult<GameSettingsData>> ReadStoredSettingsAsync(
            string key,
            CancellationToken cancellationToken)
        {
            try
            {
                return await _saveService.TryLoadAsync<GameSettingsData>(
                    key,
                    GameSettingsSaveSchema.CurrentVersion,
                    cancellationToken);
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
        }

        private async Task ActivateProfileAsync(CancellationToken cancellationToken)
        {
            if (_profile == null)
            {
                return;
            }

            if (!CanWrite)
            {
                _profile.BlockCapture("Game settings require a compatible schema before saving game data.");
                return;
            }

            _profile.Activate();
            await _profile.SaveAsync(cancellationToken);
        }

        private void CommitLoad(VersionedSaveLoadResult<GameSettingsData> result)
        {
            lock (_stateGate)
            {
                _lastLoadStatus = result.Status;
                _suppressChanges = false;

                if (result.WasMigrated && _state == GameSettingsPersistenceState.Ready)
                {
                    _dirty = true;
                    _revision++;
                }
            }

            if (result.WasMigrated && CanWrite)
            {
                ScheduleSave();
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
                case VersionedSaveLoadStatus.MigrationFailed:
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
    }
}
