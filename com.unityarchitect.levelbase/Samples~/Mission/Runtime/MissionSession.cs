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
        private readonly MissionConfig _config;
        private readonly MissionSnapshotEventChannel _snapshots;
        private readonly IUnityLifecycle _lifecycle;
        private readonly IGameClock _gameClock;
        private readonly GameplayPlayerMotor _player;
        private readonly GameplayInputReader _input;
        private readonly MissionOrbField _orbs;
        private readonly object _stopLock = new object();

        private IGamePauseHandle _focusPause;
        private IGamePauseHandle _lifecyclePause;
        private IGamePauseHandle _manualPause;
        private float _remainingSeconds;
        private int _collectedEnergy;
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
            if (pool == null)
            {
                throw new ArgumentNullException(nameof(pool));
            }

            _lifecycle = lifecycle
                ?? throw new ArgumentNullException(nameof(lifecycle));
            if (scheduler == null)
            {
                throw new ArgumentNullException(nameof(scheduler));
            }

            _gameClock = gameClock
                ?? throw new ArgumentNullException(nameof(gameClock));
            if (sceneContext == null)
            {
                throw new ArgumentNullException(nameof(sceneContext));
            }

            _player = player ?? throw new ArgumentNullException(nameof(player));
            _input = input ?? throw new ArgumentNullException(nameof(input));
            if (spawnPositions == null)
            {
                throw new ArgumentNullException(nameof(spawnPositions));
            }


            _config.Validate();
            if (spawnPositions.Length < _config.ActiveOrbCount)
            {
                throw new ArgumentException(
                    "The mission spawn plan must cover every active orb.",
                    nameof(spawnPositions));
            }

            _remainingSeconds = _config.DurationSeconds;
            _orbs = new MissionOrbField(_config, pool, scheduler, sceneContext, spawnPositions,
                () => !IsStopped && !_completed, () => Complete(false));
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
            _orbs.CollectNear(_player.Body.anchoredPosition, CollectEnergy);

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

        private bool CollectEnergy()
        {
            _collectedEnergy++;
            PublishSnapshot(true);
            return _collectedEnergy >= _config.TargetEnergy;
        }
    }
}
