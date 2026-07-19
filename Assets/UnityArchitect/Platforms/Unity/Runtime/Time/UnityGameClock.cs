using System;
using UnityArchitect.Systems.Time;

namespace UnityArchitect.Platforms.Unity.Timing
{
    internal sealed class UnityGameClock : IGameClock
    {
        private const float MinimumResumeScale = 0.0001f;
        private float _resumeScale = 1f;

        public float DeltaTime => UnityEngine.Time.deltaTime;
        public float UnscaledDeltaTime => UnityEngine.Time.unscaledDeltaTime;
        public float FixedDeltaTime => UnityEngine.Time.fixedDeltaTime;
        public float TimeScale => UnityEngine.Time.timeScale;
        public bool IsPaused => UnityEngine.Time.timeScale <= 0f;

        public event Action<float> TimeScaleChanged;

        public void SetTimeScale(float value)
        {
            if (float.IsNaN(value) ||
                float.IsInfinity(value) ||
                value < 0f)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(value),
                    "Time scale must be finite and non-negative.");
            }

            if (UnityEngine.Mathf.Approximately(
                    UnityEngine.Time.timeScale,
                    value))
            {
                return;
            }

            if (value > MinimumResumeScale)
            {
                _resumeScale = value;
            }

            UnityEngine.Time.timeScale = value;
            TimeScaleChanged?.Invoke(value);
        }

        public void Pause()
        {
            if (!IsPaused)
            {
                SetTimeScale(0f);
            }
        }

        public void Resume()
        {
            if (IsPaused)
            {
                SetTimeScale(Math.Max(MinimumResumeScale, _resumeScale));
            }
        }
    }
}
