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
        private void Complete(bool isSuccessful)
        {
            if (_completed)
            {
                return;
            }

            _completed = true;
            _successful = isSuccessful;
            _input.SetMovementEnabled(false);
            _orbs.CancelRespawns();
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

        internal MissionSnapshot CurrentSnapshot => CreateSnapshot();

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
    }
}
