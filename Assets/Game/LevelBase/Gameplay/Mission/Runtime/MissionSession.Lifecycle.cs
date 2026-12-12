using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Lifecycle;
using UnityArchitect.Platforms.Unity.Pooling;
using UnityArchitect.Systems.Scheduling;
using UnityArchitect.Systems.Time;
using Game.Gameplay;

namespace Game.Mission
{
    internal sealed partial class MissionSession
    {
        internal async Task StartAsync(
            CancellationToken cancellationToken = default)
        {
            if (_started)
            {
                throw new InvalidOperationException(
                    "The mission session has already started.");
            }

            ThrowIfStopped();
            _started = true;
            _startupSettlement = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            Exception startupFailure = null;
            try
            {
                await StartRuntimeAsync(cancellationToken);
            }
            catch (Exception exception)
            {
                startupFailure = exception;
            }
            finally
            {
                _startupSettlement.TrySetResult(true);
            }

            if (startupFailure != null)
            {
                try
                {
                    await StopAsync();
                }
                catch (Exception cleanupException)
                {
                    throw new AggregateException("Mission startup and cleanup failed.", startupFailure, cleanupException);
                }
                System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(startupFailure).Throw();
            }
        }

        private async Task StartRuntimeAsync(CancellationToken cancellationToken)
        {
            await _pool.PreloadAsync(
                _config.EnergyOrbAddress,
                _config.ActiveOrbCount,
                _config.MaximumRetainedOrbs,
                cancellationToken);

            for (int index = 0; index < _config.ActiveOrbCount; index++)
            {
                CheckStartupAdmission(cancellationToken);
                if (!TrySpawnOrb())
                {
                    throw new InvalidOperationException(
                        "The prewarmed mission orb pool could not rent " +
                        "an expected instance.");
                }
            }

            CheckStartupAdmission(cancellationToken);
            _input.SetMovementEnabled(true);
            CheckStartupAdmission(cancellationToken);
            _lifecycle.Updated += Tick;
            CheckStartupAdmission(cancellationToken);
            _lifecycle.FocusChanged += OnFocusChanged;
            CheckStartupAdmission(cancellationToken);
            _lifecycle.PauseChanged += OnPauseChanged;
            CheckStartupAdmission(cancellationToken);
            _lifecycle.Quitting += OnQuitting;
            CheckStartupAdmission(cancellationToken);
            PublishSnapshot(true);
            CheckStartupAdmission(cancellationToken);
        }

        private void CheckStartupAdmission(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            ThrowIfStopped();
        }

        internal void SetPaused(bool isPaused)
        {
            ThrowIfStopped();
            SetPause(ref _manualPause, isPaused);
        }

        internal bool TrySetPaused(bool isPaused)
        {
            if (IsStopped)
            {
                return false;
            }

            SetPause(ref _manualPause, isPaused);
            return true;
        }

        internal Task StopAsync()
        {
            TaskCompletionSource<bool> completion;
            lock (_stopLock)
            {
                if (_stopTask != null)
                {
                    return _stopTask;
                }

                _stopRequested = true;
                completion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                _stopTask = completion.Task;
            }

            _ = CompleteStopAsync(completion);
            return completion.Task;
        }

        private async Task CompleteStopAsync(TaskCompletionSource<bool> completion)
        {
            try
            {
                // Keep startup-owned resources alive until preload and admission have settled.
                if (_startupSettlement != null)
                {
                    await _startupSettlement.Task;
                }
                await StopCoreAsync();
                completion.TrySetResult(true);
            }
            catch (Exception exception)
            {
                completion.TrySetException(exception);
            }
        }

        private async Task StopCoreAsync()
        {
            StopRuntime();

            for (int index = 0; index < _pendingReturns.Count; index++)
            {
                try
                {
                    await _pool.ReturnAsync(
                        _pendingReturns[index],
                        CancellationToken.None);
                }
                catch (Exception exception)
                {
                    RecordStopFailure(exception);
                }
            }

            _pendingReturns.Clear();
            if (_stopFailures != null)
            {
                throw new AggregateException("Mission cleanup failed.", _stopFailures);
            }
        }

        private void StopRuntime()
        {
            if (_runtimeStopped)
            {
                return;
            }

            _runtimeStopped = true;
            TryStopAction(() => _lifecycle.Updated -= Tick);
            TryStopAction(() => _lifecycle.FocusChanged -= OnFocusChanged);
            TryStopAction(() => _lifecycle.PauseChanged -= OnPauseChanged);
            TryStopAction(() => _lifecycle.Quitting -= OnQuitting);
            TryStopAction(() => _input.SetMovementEnabled(false));
            TryStopAction(CancelRespawns);
            TryStopAction(() => ReleasePause(ref _focusPause));
            TryStopAction(() => ReleasePause(ref _lifecyclePause));
            TryStopAction(() => ReleasePause(ref _manualPause));

            for (int index = _activeOrbs.Count - 1; index >= 0; index--)
            {
                try
                {
                    ReturnOrQueue(_activeOrbs[index].Instance);
                }
                catch (Exception exception)
                {
                    RecordStopFailure(exception);
                }
            }

            _activeOrbs.Clear();
        }

        private void SetPause(
            ref IGamePauseHandle pauseHandle,
            bool shouldPause)
        {
            if (shouldPause)
            {
                pauseHandle ??= _gameClock.AcquirePause();
                return;
            }

            pauseHandle?.Dispose();
            pauseHandle = null;
        }

        private static void ReleasePause(ref IGamePauseHandle pauseHandle)
        {
            IGamePauseHandle ownedHandle = pauseHandle;
            pauseHandle = null;
            ownedHandle?.Dispose();
        }

        private void TryStopAction(Action action)
        {
            try
            {
                action();
            }
            catch (Exception exception)
            {
                RecordStopFailure(exception);
            }
        }

        private void RecordStopFailure(Exception exception)
        {
            _stopFailures ??= new List<Exception>();
            _stopFailures.Add(exception);
        }

        private void ThrowIfStopped()
        {
            if (IsStopped)
            {
                throw new ObjectDisposedException(nameof(MissionSession));
            }
        }

        private void OnFocusChanged(bool hasFocus)
        {
            if (!IsStopped)
            {
                SetPause(ref _focusPause, !hasFocus);
            }
        }

        private void OnPauseChanged(bool isPaused)
        {
            if (!IsStopped)
            {
                SetPause(ref _lifecyclePause, isPaused);
            }
        }

        private void OnQuitting()
        {
            if (_startupSettlement != null && !_startupSettlement.Task.IsCompleted)
            {
                _stopRequested = true;
                return;
            }
            StopRuntime();
        }
    }
}
