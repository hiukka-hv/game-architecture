using System;
using UnityEngine;

namespace Game.Loading
{
    [CreateAssetMenu(fileName = "LoadingConfig", menuName = "Unity Architect/Loading/Loading Config")]
    public sealed class LoadingConfig : ScriptableObject
    {
        [Min(0f)]
        [Tooltip("Minimum time the loading UI remains fully visible after its show animation.")]
        [SerializeField]
        private float minimumDisplayDuration;

        public float MinimumDisplayDuration => minimumDisplayDuration;

        public void Validate()
        {
            GetValidatedMinimumDisplayDuration();
        }

        internal TimeSpan GetValidatedMinimumDisplayDuration()
        {
            float seconds = minimumDisplayDuration;
            if (float.IsNaN(seconds) || float.IsInfinity(seconds) || seconds < 0f)
            {
                throw new InvalidOperationException("Minimum loading duration must be a finite, non-negative value.");
            }

            TimeSpan duration;
            try
            {
                duration = TimeSpan.FromSeconds(seconds);
            }
            catch (OverflowException exception)
            {
                throw new InvalidOperationException("Minimum loading duration exceeds the supported TimeSpan range.", exception);
            }

            if (seconds > 0f && duration == TimeSpan.Zero)
            {
                throw new InvalidOperationException("Minimum loading duration is too small to represent as a non-zero TimeSpan.");
            }

            return duration;
        }
    }
}
