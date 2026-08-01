using System;
using UnityArchitect.Systems.Time;

namespace UnityArchitect.Platforms.Unity.Timing
{
    internal sealed class UnityGameClock : IGameClock, IDisposable
    {
        private readonly float _initialScale;
        private float _resumeScale;
        private float _lastAppliedScale;
        private bool _disposed;

        public float DeltaTime => UnityEngine.Time.deltaTime;
        public float UnscaledDeltaTime => UnityEngine.Time.unscaledDeltaTime;
        public float FixedDeltaTime => UnityEngine.Time.fixedDeltaTime;
        public float TimeScale => UnityEngine.Time.timeScale;
        public bool IsPaused => UnityEngine.Time.timeScale <= 0f;

        public event Action<float> TimeScaleChanged;

        public UnityGameClock()
        {
            _initialScale = UnityEngine.Time.timeScale;
            _lastAppliedScale = _initialScale;
            _resumeScale = _initialScale > 0f
                ? _initialScale
                : 1f;
        }

        public void SetTimeScale(float value)
        {
            ThrowIfDisposed();

            if (float.IsNaN(value) ||
                float.IsInfinity(value) ||
                value < 0f)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(value),
                    "Time scale must be finite and non-negative.");
            }

            if (UnityEngine.Time.timeScale == value)
            {
                return;
            }

            if (value > 0f)
            {
                _resumeScale = value;
            }

            UnityEngine.Time.timeScale = value;
            _lastAppliedScale = value;
            TimeScaleChanged?.Invoke(value);
        }

        public void Pause()
        {
            ThrowIfDisposed();

            if (!IsPaused)
            {
                SetTimeScale(0f);
            }
        }

        public void Resume()
        {
            ThrowIfDisposed();

            if (IsPaused)
            {
                SetTimeScale(_resumeScale);
            }
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            TimeScaleChanged = null;

            if (UnityEngine.Time.timeScale == _lastAppliedScale)
            {
                UnityEngine.Time.timeScale = _initialScale;
            }
        }

        private void ThrowIfDisposed()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(UnityGameClock));
            }
        }
    }
}
