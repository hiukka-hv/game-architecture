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

        internal bool IsStopped => _runtimeStopped;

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

            if (_runtimeStopped)
            {
                throw new ObjectDisposedException(nameof(MissionSession));
            }

            _started = true;
            try
            {
                await _pool.PreloadAsync(
                    _config.EnergyOrbAddress,
                    _config.ActiveOrbCount,
                    _config.MaximumRetainedOrbs,
                    cancellationToken);

                for (int index = 0;
                     index < _config.ActiveOrbCount;
                     index++)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    if (!TrySpawnOrb())
                    {
                        throw new InvalidOperationException(
                            "The prewarmed mission orb pool could not rent " +
                            "an expected instance.");
                    }
                }

                _input.SetMovementEnabled(true);
                _lifecycle.Updated += Tick;
                _lifecycle.FocusChanged += OnFocusChanged;
                _lifecycle.PauseChanged += OnPauseChanged;
                _lifecycle.Quitting += OnQuitting;
                PublishSnapshot(true);
            }
            catch
            {
                await StopAsync();
                throw;
            }
        }

        internal void SetPaused(bool isPaused)
        {
            ThrowIfStopped();
            SetPause(ref _manualPause, isPaused);
        }

        internal bool TrySetPaused(bool isPaused)
        {
            if (_runtimeStopped)
            {
                return false;
            }

            SetPause(ref _manualPause, isPaused);
            return true;
        }

        internal async Task StopAsync()
        {
            StopRuntime();

            for (int index = 0; index < _pendingReturns.Count; index++)
            {
                await _pool.ReturnAsync(
                    _pendingReturns[index],
                    CancellationToken.None);
            }

            _pendingReturns.Clear();
        }

        private void Tick()
        {
            if (_runtimeStopped || _completed || _gameClock.IsPaused)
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
                    if (!_runtimeStopped && !_completed && !TrySpawnOrb())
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

            EnergyOrbView orb = instance.GetComponent<EnergyOrbView>();
            if (orb == null)
            {
                _pool.TryReturn(instance);
                throw new InvalidOperationException(
                    $"Mission orb '{_config.EnergyOrbAddress}' requires " +
                    $"{nameof(EnergyOrbView)}.");
            }

            orb.ValidateConfiguration();
            orb.PlaceAt(
                _spawnPositions[_nextSpawnIndex % _spawnPositions.Length]);
            _nextSpawnIndex++;
            _activeOrbs.Add(new ActiveOrb(instance, orb));
            instance.SetActive(true);
            return true;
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
                _started && !_runtimeStopped && !_completed,
                _completed,
                _successful);
        }

        private void OnFocusChanged(bool hasFocus)
        {
            SetPause(ref _focusPause, !hasFocus);
        }

        private void OnPauseChanged(bool isPaused)
        {
            SetPause(ref _lifecyclePause, isPaused);
        }

        private void OnQuitting()
        {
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
            _lifecycle.Updated -= Tick;
            _lifecycle.FocusChanged -= OnFocusChanged;
            _lifecycle.PauseChanged -= OnPauseChanged;
            _lifecycle.Quitting -= OnQuitting;
            CancelRespawns();
            ReleasePause(ref _focusPause);
            ReleasePause(ref _lifecyclePause);
            ReleasePause(ref _manualPause);

            for (int index = _activeOrbs.Count - 1; index >= 0; index--)
            {
                ReturnOrQueue(_activeOrbs[index].Instance);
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
            for (int index = 0; index < _respawnTasks.Count; index++)
            {
                _respawnTasks[index]?.Dispose();
            }

            _respawnTasks.Clear();
        }

        private static void ReleasePause(ref IGamePauseHandle pauseHandle)
        {
            pauseHandle?.Dispose();
            pauseHandle = null;
        }

        private void ThrowIfStopped()
        {
            if (_runtimeStopped)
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
