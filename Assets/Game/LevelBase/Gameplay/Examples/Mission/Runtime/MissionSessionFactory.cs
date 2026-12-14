using System;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Lifecycle;
using UnityArchitect.Platforms.Unity.Pooling;
using UnityArchitect.Systems.Scheduling;
using UnityArchitect.Systems.Threading;
using UnityArchitect.Systems.Time;
using Game.Gameplay;

namespace Game.Mission
{
    internal sealed class MissionSessionFactory
    {
        private readonly MissionConfig _config;
        private readonly MissionSnapshotEventChannel _snapshots;
        private readonly IUnityGameObjectPoolService _pool;
        private readonly IUnityLifecycle _lifecycle;
        private readonly IScheduler _scheduler;
        private readonly IGameClock _gameClock;
        private readonly IMainThreadDispatcher _dispatcher;
        private readonly int _spawnPositionCount;
        private readonly float _spawnRadius;
        private readonly object _activeGate = new object();
        private MissionSession _activeSession;

        public MissionSessionFactory(
            MissionConfig config,
            MissionSnapshotEventChannel snapshots,
            IUnityGameObjectPoolService pool,
            IUnityLifecycle lifecycle,
            IScheduler scheduler,
            IGameClock gameClock,
            IMainThreadDispatcher dispatcher)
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
            _dispatcher = dispatcher
                ?? throw new ArgumentNullException(nameof(dispatcher));
            _config.Validate();
            _spawnPositionCount = Math.Max(_config.ActiveOrbCount, 8);
            _spawnRadius = _config.SpawnRadius;
        }

        public async Task<MissionSession> CreateAsync(
            GameplaySceneContext sceneContext,
            GameplayPlayerMotor player,
            GameplayInputReader input,
            CancellationToken cancellationToken = default)
        {
            if (sceneContext == null)
            {
                throw new ArgumentNullException(nameof(sceneContext));
            }

            if (player == null)
            {
                throw new ArgumentNullException(nameof(player));
            }

            if (input == null)
            {
                throw new ArgumentNullException(nameof(input));
            }

            int spawnPositionCount = _spawnPositionCount;
            float spawnRadius = _spawnRadius;
            Vector2[] spawnPositions = await Task.Run(
                () => BuildSpawnPositions(
                    spawnPositionCount,
                    spawnRadius),
                cancellationToken);
            MissionSession session = null;

            await _dispatcher.InvokeAsync(
                () =>
                {
                    sceneContext.ValidateConfiguration();
                    _ = player.Body;
                    session = new MissionSession(
                        _config,
                        _snapshots,
                        _pool,
                        _lifecycle,
                        _scheduler,
                        _gameClock,
                        sceneContext,
                        player,
                        input,
                        spawnPositions);
                },
                cancellationToken);

            return session;
        }

        internal void SetActive(MissionSession session)
        {
            if (session == null)
            {
                throw new ArgumentNullException(nameof(session));
            }

            lock (_activeGate)
            {
                if (session.IsStopped)
                {
                    throw new InvalidOperationException("A stopped mission session cannot become active.");
                }

                if (_activeSession != null &&
                    !ReferenceEquals(_activeSession, session))
                {
                    throw new InvalidOperationException(
                        "Another mission session is already active.");
                }

                _activeSession = session;
            }
        }

        internal void ClearActive(MissionSession session)
        {
            lock (_activeGate)
            {
                if (ReferenceEquals(_activeSession, session))
                {
                    _activeSession = null;
                }
            }
        }

        internal bool TryGetActiveSession(out MissionSession session)
        {
            lock (_activeGate)
            {
                if (_activeSession == null || _activeSession.IsStopped)
                {
                    _activeSession = null;
                    session = null;
                    return false;
                }

                session = _activeSession;
                return true;
            }
        }

        internal bool TrySetPaused(bool isPaused)
        {
            return TryGetActiveSession(out MissionSession session) && session.TrySetPaused(isPaused);
        }

        internal bool TryGetSnapshot(out MissionSnapshot snapshot)
        {
            if (!TryGetActiveSession(out MissionSession session))
            {
                snapshot = default;
                return false;
            }

            snapshot = session.CurrentSnapshot;
            return true;
        }

        private static Vector2[] BuildSpawnPositions(
            int count,
            float radius)
        {
            Vector2[] positions = new Vector2[count];
            double step = Math.PI * 2d / count;

            for (int index = 0; index < count; index++)
            {
                double angle = step * index;
                positions[index] = new Vector2(
                    (float)(Math.Cos(angle) * radius),
                    (float)(Math.Sin(angle) * radius));
            }

            return positions;
        }
    }
}
