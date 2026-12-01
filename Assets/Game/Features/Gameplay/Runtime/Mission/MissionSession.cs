using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Lifecycle;
using UnityArchitect.Platforms.Unity.Pooling;
using UnityArchitect.Systems.Scheduling;
using UnityArchitect.Systems.Time;

namespace Game.Gameplay
{
    internal sealed class MissionSession
    {
        private readonly MissionConfig _config;
        private readonly MissionSnapshotEventChannel _snapshots;
        private readonly IUnityGameObjectPoolService _pool;
        private readonly IUnityLifecycle _lifecycle;
        private readonly IScheduler _scheduler;
        private readonly IGameClock _gameClock;
        private readonly GameplaySceneContext _sceneContext;
        private readonly GameplayPlayerMotor _player;
        private readonly GameplayInputReader _input;
        private readonly Vector2[] _spawnPositions;
        private readonly List<ActiveOrb> _activeOrbs =
            new List<ActiveOrb>();
        private readonly List<IScheduledTask> _respawnTasks =
            new List<IScheduledTask>();
        private readonly List<GameObject> _pendingReturns =
            new List<GameObject>();
        private readonly object _stopLock = new object();

        private IGamePauseHandle _focusPause;
        private IGamePauseHandle _lifecyclePause;
        private IGamePauseHandle _manualPause;
        private float _remainingSeconds;
        private int _collectedEnergy;
        private int _nextSpawnIndex;
        private int _lastPublishedSecond = -1;
        private bool _started;
        private bool _completed;
        private bool _successful;
        private bool _runtimeStopped;
        private bool _stopRequested;
        private TaskCompletionSource<bool> _startupSettlement;
        private Task _stopTask;
        private List<Exception> _stopFailures;

        internal bool IsStopped => _stopRequested || _runtimeStopped;

        internal MissionSnapshot CurrentSnapshot => CreateSnapshot();

        internal MissionSession(
            MissionConfig config,
            MissionSnapshotEventChannel snapshots,
            IUnityGameObjectPoolService pool,
            IUnityLifecycle lifecycle,
            IScheduler scheduler,
            IGameClock gameClock,
            GameplaySceneContext sceneContext,
            GameplayPlayerMotor player,
            GameplayInputReader input,
            Vector2[] spawnPositions)
        {
            _config = config ?? throw new ArgumentNullException(nameof(config));
            _snapshots = snapshots
                ?? throw new ArgumentNullException(nameof(snapshots));
            _pool = pool ?? throw new ArgumentNullException(nameof(pool));
            _lifecycle = lifecycle
                ?? throw new ArgumentNullException(nameof(lifecycle));
            _scheduler = scheduler
                ?? throw new ArgumentNullException(nameof(scheduler));
            _gameClock = gameClock
                ?? throw new ArgumentNullException(nameof(gameClock));
            _sceneContext = sceneContext
                ?? throw new ArgumentNullException(nameof(sceneContext));
            _player = player ?? throw new ArgumentNullException(nameof(player));
            _input = input ?? throw new ArgumentNullException(nameof(input));
            _spawnPositions = spawnPositions
                ?? throw new ArgumentNullException(nameof(spawnPositions));

            _config.Validate();
            if (_spawnPositions.Length < _config.ActiveOrbCount)
            {
                throw new ArgumentException(
                    "The mission spawn plan must cover every active orb.",
                    nameof(spawnPositions));
            }

            _remainingSeconds = _config.DurationSeconds;
        }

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

        private void Tick()
        {
            if (IsStopped || _completed || _gameClock.IsPaused)
            {
                return;
            }

            float deltaTime = _gameClock.DeltaTime;
            if (float.IsNaN(deltaTime) ||
                float.IsInfinity(deltaTime) ||
                deltaTime < 0f)
            {
                throw new InvalidOperationException(
                    "The game clock returned an invalid delta time.");
            }

            _remainingSeconds = Mathf.Max(0f, _remainingSeconds - deltaTime);
            CollectOverlappingOrbs();

            if (_collectedEnergy >= _config.TargetEnergy)
            {
                Complete(true);
                return;
            }

            if (_remainingSeconds <= 0f)
            {
                Complete(false);
                return;
            }

            PublishSnapshot(false);
        }

        private void CollectOverlappingOrbs()
        {
            Vector2 playerPosition = _player.Body.anchoredPosition;
            float radiusSquared =
                _config.CollectionRadius * _config.CollectionRadius;

            for (int index = _activeOrbs.Count - 1; index >= 0; index--)
            {
                ActiveOrb activeOrb = _activeOrbs[index];
                if (activeOrb.View == null)
                {
                    _activeOrbs.RemoveAt(index);
                    ReturnOrQueue(activeOrb.Instance);
                    ScheduleRespawn();
                    continue;
                }

                Vector2 offset =
                    activeOrb.View.Body.anchoredPosition - playerPosition;
                if (offset.sqrMagnitude > radiusSquared ||
                    !_pool.TryReturn(activeOrb.Instance))
                {
                    continue;
                }

                _activeOrbs.RemoveAt(index);
                _collectedEnergy++;
                PublishSnapshot(true);

                if (_collectedEnergy >= _config.TargetEnergy)
                {
                    break;
                }

                ScheduleRespawn();
            }
        }

        private void ScheduleRespawn()
        {
            IScheduledTask task = null;
            task = _scheduler.Schedule(
                TimeSpan.FromSeconds(_config.RespawnDelaySeconds),
                () =>
                {
                    _respawnTasks.Remove(task);
                    if (!IsStopped && !_completed && !TrySpawnOrb())
                    {
                        Complete(false);
                    }
                },
                ScheduleTimeMode.Scaled);
            _respawnTasks.Add(task);
        }

        private bool TrySpawnOrb()
        {
            if (!_pool.TryRent(
                    _config.EnergyOrbAddress,
                    out GameObject instance,
                    _sceneContext.RuntimeEntitiesRoot,
                    _config.MaximumRetainedOrbs,
                    false))
            {
                return false;
            }

            bool ownershipTracked = false;
            try
            {
                EnergyOrbView orb = instance.GetComponent<EnergyOrbView>();
                if (orb == null)
                {
                    throw new InvalidOperationException(
                        $"Mission orb '{_config.EnergyOrbAddress}' requires " +
                        $"{nameof(EnergyOrbView)}.");
                }

                orb.ValidateConfiguration();
                orb.PlaceAt(
                    _spawnPositions[_nextSpawnIndex % _spawnPositions.Length]);
                _activeOrbs.Add(new ActiveOrb(instance, orb));
                ownershipTracked = true;
                _nextSpawnIndex++;
                instance.SetActive(true);
                return true;
            }
            catch (Exception spawnException)
            {
                if (!ownershipTracked)
                {
                    try
                    {
                        ReturnOrQueue(instance);
                    }
                    catch (Exception cleanupException)
                    {
                        throw new AggregateException(
                            "Mission orb setup and pool return failed.",
                            spawnException,
                            cleanupException);
                    }
                }

                throw;
            }
        }

        private void Complete(bool isSuccessful)
        {
            if (_completed)
            {
                return;
            }

            _completed = true;
            _successful = isSuccessful;
            _input.SetMovementEnabled(false);
            CancelRespawns();
            PublishSnapshot(true);
        }

        private void PublishSnapshot(bool force)
        {
            int visibleSecond = Mathf.CeilToInt(_remainingSeconds);
            if (!force && visibleSecond == _lastPublishedSecond)
            {
                return;
            }

            _lastPublishedSecond = visibleSecond;
            _snapshots.Raise(CreateSnapshot());
        }

        private MissionSnapshot CreateSnapshot()
        {
            return new MissionSnapshot(
                _collectedEnergy,
                _config.TargetEnergy,
                Mathf.Max(0f, _remainingSeconds),
                _started && !IsStopped && !_completed,
                _completed,
                _successful);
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

        private void ReturnOrQueue(GameObject instance)
        {
            if (!_pool.TryReturn(instance))
            {
                _pendingReturns.Add(instance);
            }
        }

        private void CancelRespawns()
        {
            List<Exception> failures = null;
            for (int index = 0; index < _respawnTasks.Count; index++)
            {
                try
                {
                    _respawnTasks[index]?.Dispose();
                }
                catch (Exception exception)
                {
                    failures ??= new List<Exception>();
                    failures.Add(exception);
                }
            }

            _respawnTasks.Clear();
            if (failures != null)
            {
                throw new AggregateException("Cancelling mission respawns failed.", failures);
            }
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

        private readonly struct ActiveOrb
        {
            internal GameObject Instance { get; }

            internal EnergyOrbView View { get; }

            internal ActiveOrb(GameObject instance, EnergyOrbView view)
            {
                Instance = instance
                    ?? throw new ArgumentNullException(nameof(instance));
                View = view ?? throw new ArgumentNullException(nameof(view));
            }
        }
    }
}
