using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Pooling;
using UnityArchitect.Systems.Scheduling;
using Game.Gameplay;

namespace Game.Mission
{
    internal sealed class MissionOrbField
    {
        private readonly MissionConfig _config;
        private readonly IUnityGameObjectPoolService _pool;
        private readonly IScheduler _scheduler;
        private readonly GameplaySceneContext _sceneContext;
        private readonly Vector2[] _spawnPositions;
        private readonly Func<bool> _canRespawn;
        private readonly Action _respawnFailed;
        private readonly List<ActiveOrb> _activeOrbs = new List<ActiveOrb>();
        private readonly List<IScheduledTask> _respawnTasks = new List<IScheduledTask>();
        private readonly List<GameObject> _pendingReturns = new List<GameObject>();
        private int _nextSpawnIndex;

        internal MissionOrbField(MissionConfig config, IUnityGameObjectPoolService pool, IScheduler scheduler,
            GameplaySceneContext sceneContext, Vector2[] spawnPositions, Func<bool> canRespawn, Action respawnFailed)
        {
            _config = config;
            _pool = pool;
            _scheduler = scheduler;
            _sceneContext = sceneContext;
            _spawnPositions = spawnPositions;
            _canRespawn = canRespawn;
            _respawnFailed = respawnFailed;
        }

        internal Task PreloadAsync(CancellationToken cancellationToken) => _pool.PreloadAsync(
            _config.EnergyOrbAddress, _config.ActiveOrbCount, _config.MaximumRetainedOrbs, cancellationToken);

        internal void CollectNear(Vector2 playerPosition, Func<bool> collected)
        {
            float radiusSquared = _config.CollectionRadius * _config.CollectionRadius;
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

                Vector2 offset = activeOrb.View.Body.anchoredPosition - playerPosition;
                if (offset.sqrMagnitude > radiusSquared || !_pool.TryReturn(activeOrb.Instance))
                {
                    continue;
                }

                _activeOrbs.RemoveAt(index);
                if (collected())
                {
                    break;
                }

                ScheduleRespawn();
            }
        }

        internal bool TrySpawn()
        {
            if (!_pool.TryRent(_config.EnergyOrbAddress, out GameObject instance, _sceneContext.RuntimeEntitiesRoot,
                    _config.MaximumRetainedOrbs, false))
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
                        $"Mission orb '{_config.EnergyOrbAddress}' requires {nameof(EnergyOrbView)}.");
                }

                orb.ValidateConfiguration();
                orb.PlaceAt(_spawnPositions[_nextSpawnIndex % _spawnPositions.Length]);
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
                        throw new AggregateException("Mission orb setup and pool return failed.", spawnException,
                            cleanupException);
                    }
                }

                throw;
            }
        }

        internal void CancelRespawns()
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

        internal void ReturnActive(Action<Exception> recordFailure)
        {
            for (int index = _activeOrbs.Count - 1; index >= 0; index--)
            {
                try
                {
                    ReturnOrQueue(_activeOrbs[index].Instance);
                }
                catch (Exception exception)
                {
                    recordFailure(exception);
                }
            }

            _activeOrbs.Clear();
        }

        internal async Task ReturnPendingAsync(Action<Exception> recordFailure)
        {
            for (int index = 0; index < _pendingReturns.Count; index++)
            {
                try
                {
                    await _pool.ReturnAsync(_pendingReturns[index], CancellationToken.None);
                }
                catch (Exception exception)
                {
                    recordFailure(exception);
                }
            }

            _pendingReturns.Clear();
        }

        private void ScheduleRespawn()
        {
            IScheduledTask task = null;
            task = _scheduler.Schedule(TimeSpan.FromSeconds(_config.RespawnDelaySeconds), () =>
            {
                _respawnTasks.Remove(task);
                if (_canRespawn() && !TrySpawn())
                {
                    _respawnFailed();
                }
            }, ScheduleTimeMode.Scaled);
            _respawnTasks.Add(task);
        }

        private void ReturnOrQueue(GameObject instance)
        {
            if (!_pool.TryReturn(instance))
            {
                _pendingReturns.Add(instance);
            }
        }

        private readonly struct ActiveOrb
        {
            internal GameObject Instance { get; }

            internal EnergyOrbView View { get; }

            internal ActiveOrb(GameObject instance, EnergyOrbView view)
            {
                Instance = instance ?? throw new ArgumentNullException(nameof(instance));
                View = view ?? throw new ArgumentNullException(nameof(view));
            }
        }
    }
}
