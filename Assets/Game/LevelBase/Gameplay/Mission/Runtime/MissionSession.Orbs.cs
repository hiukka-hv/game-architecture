using System;
using System.Collections.Generic;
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
    }
}
