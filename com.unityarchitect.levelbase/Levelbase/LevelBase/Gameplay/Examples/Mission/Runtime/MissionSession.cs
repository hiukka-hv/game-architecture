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
