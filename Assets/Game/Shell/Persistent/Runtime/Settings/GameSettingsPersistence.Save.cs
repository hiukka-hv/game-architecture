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
                await WriteAsync(key, data, cancellationToken);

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

        private Task WriteAsync(string key, GameSettingsData data, CancellationToken cancellationToken)
        {
            return _profile != null
                ? _profile.SaveAsync(cancellationToken)
                : _saveService.SaveAsync(key, data, GameSettingsSaveSchema.CurrentVersion, cancellationToken);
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
                while (TryClaimDebounceRequest(out int revision))
                {
                    await Task.Yield();
                    await Task.Delay(_saveDebounce, _debounceStopSource.Token);

                    DebounceDecision decision = DecideDebouncedFlush(revision, out Operation operation);

                    if (decision == DebounceDecision.Stop)
                    {
                        return;
                    }

                    if (decision == DebounceDecision.Flush)
                    {
                        await FlushOwnedAsync(operation);
                    }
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

        /// <summary>Consumes the pending save request; false when there is none or persistence is stopping.</summary>
        private bool TryClaimDebounceRequest(out int revision)
        {
            lock (_stateGate)
            {
                revision = _revision;

                if (!_debounceRequested || _stopping || _disposed)
                {
                    return false;
                }

                _debounceRequested = false;
                return true;
            }
        }

        private enum DebounceDecision
        {
            Stop,
            Skip,
            Flush
        }

        /// <summary>
        /// After the debounce delay: flush only when nothing changed meanwhile and the data is still dirty;
        /// a newer change re-arms the debounce instead.
        /// </summary>
        private DebounceDecision DecideDebouncedFlush(int revision, out Operation operation)
        {
            operation = null;

            lock (_stateGate)
            {
                if (_stopping || _disposed)
                {
                    return DebounceDecision.Stop;
                }

                if (_debounceRequested || _revision != revision)
                {
                    _debounceRequested |= _dirty;
                    return DebounceDecision.Skip;
                }

                if (!_dirty)
                {
                    return DebounceDecision.Skip;
                }

                operation = AcquireOperation(CancellationToken.None);
                return DebounceDecision.Flush;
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
    }
}
