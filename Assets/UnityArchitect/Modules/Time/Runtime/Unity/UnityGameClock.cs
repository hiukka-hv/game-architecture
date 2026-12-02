using System;
using System.Collections.Generic;
using System.Threading;
using UnityArchitect.Platforms.Unity.Lifecycle;
using UnityArchitect.Systems.Time;

namespace UnityArchitect.Platforms.Unity.Timing
{
    internal sealed class UnityGameClock : IGameClock, IDisposable
    {
        private readonly IUnityLifecycle _lifecycle;
        private readonly HashSet<PauseHandle> _pauseHandles =
            new HashSet<PauseHandle>();
        private readonly int _mainThreadId;
        private float _externalScale;
        private float _resumeScale;
        private int _notificationVersion;
        private float _lastAppliedScale;
        private float _observedScale;
        private bool _preserveExistingExternalPause;
        private bool _disposed;

        public float DeltaTime => UnityEngine.Time.deltaTime;
        public float UnscaledDeltaTime => UnityEngine.Time.unscaledDeltaTime;
        public float FixedDeltaTime => UnityEngine.Time.fixedDeltaTime;
        public float TimeScale => UnityEngine.Time.timeScale;
        public float DesiredTimeScale => _resumeScale;
        public bool IsPaused => UnityEngine.Time.timeScale <= 0f;

        public event Action<float> TimeScaleChanged;

        public UnityGameClock(IUnityLifecycle lifecycle)
        {
            _lifecycle = lifecycle
                ?? throw new ArgumentNullException(nameof(lifecycle));
            _mainThreadId = Thread.CurrentThread.ManagedThreadId;
            _externalScale = UnityEngine.Time.timeScale;
            _lastAppliedScale = _externalScale;
            _observedScale = _externalScale;
            _resumeScale = _externalScale > 0f
                ? _externalScale
                : 1f;
            _lifecycle.Updated += ObserveTimeScale;
        }

        public void SetTimeScale(float value)
        {
            ThrowIfDisposed();

            if (float.IsNaN(value) ||
                float.IsInfinity(value) ||
                value <= 0f)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(value),
                    "Time scale must be finite and greater than zero. " +
                    "Use AcquirePause to pause game time.");
            }

            EnsureMainThread();
            _resumeScale = value;

            if (_pauseHandles.Count > 0)
            {
                return;
            }

            ApplyTimeScale(value);
        }

        public IGamePauseHandle AcquirePause()
        {
            ThrowIfDisposed();
            EnsureMainThread();

            PauseHandle handle = new PauseHandle(this);
            bool isFirst = _pauseHandles.Count == 0;
            _pauseHandles.Add(handle);

            if (isFirst)
            {
                float current = UnityEngine.Time.timeScale;
                if (current > 0f)
                {
                    _resumeScale = current;
                }
                else
                {
                    _preserveExistingExternalPause = true;
                }

                ApplyTimeScale(0f);
            }

            return handle;
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            EnsureMainThread();
            _disposed = true;
            _lifecycle.Updated -= ObserveTimeScale;

            foreach (PauseHandle handle in _pauseHandles)
            {
                handle.Deactivate();
            }

            _pauseHandles.Clear();
            TimeScaleChanged = null;

            if (UnityEngine.Time.timeScale == _lastAppliedScale)
            {
                UnityEngine.Time.timeScale = _externalScale;
            }
        }

        private void ReleasePause(PauseHandle handle)
        {
            if (_disposed)
            {
                handle.Deactivate();
                return;
            }

            EnsureMainThread();

            if (!_pauseHandles.Remove(handle))
            {
                handle.Deactivate();
                return;
            }

            handle.Deactivate();

            if (_pauseHandles.Count == 0)
            {
                if (_preserveExistingExternalPause)
                {
                    _preserveExistingExternalPause = false;
                    return;
                }

                ApplyTimeScale(_resumeScale);
            }
        }

        private void ObserveTimeScale()
        {
            if (_disposed)
            {
                return;
            }

            TrackExternalScale();
            float current = UnityEngine.Time.timeScale;

            if (_pauseHandles.Count > 0 && current != 0f)
            {
                if (current > 0f)
                {
                    _resumeScale = current;
                    _preserveExistingExternalPause = false;
                }

                ApplyTimeScale(0f);
                return;
            }

            if (current > 0f)
            {
                _resumeScale = current;
            }

            NotifyIfChanged(current);
        }

        // A positive value this clock did not apply belongs to an external owner and is what Dispose must restore.
        // An external pause is never a restore target; while it lasts Dispose leaves it alone.
        private void TrackExternalScale()
        {
            float current = UnityEngine.Time.timeScale;

            if (current > 0f && current != _lastAppliedScale)
            {
                _externalScale = current;
                _lastAppliedScale = current;
            }
        }

        private void ApplyTimeScale(float value)
        {
            TrackExternalScale();

            if (UnityEngine.Time.timeScale != value)
            {
                UnityEngine.Time.timeScale = value;
                _lastAppliedScale = value;
            }

            NotifyIfChanged(value);
        }

        private void NotifyIfChanged(float value)
        {
            if (_observedScale == value)
            {
                return;
            }

            _observedScale = value;
            int version = ++_notificationVersion;
            Action<float> handlers = TimeScaleChanged;
            if (handlers == null)
            {
                return;
            }

            Delegate[] invocationList = handlers.GetInvocationList();
            for (int index = 0; index < invocationList.Length; index++)
            {
                if (_disposed || _notificationVersion != version)
                {
                    // A subscriber disposed the clock or already published a newer value to everyone.
                    return;
                }

                try
                {
                    ((Action<float>)invocationList[index])(value);
                }
                catch (Exception exception)
                {
                    UnityEngine.Debug.LogException(exception);
                }
            }
        }

        private void EnsureMainThread()
        {
            if (Thread.CurrentThread.ManagedThreadId != _mainThreadId)
            {
                throw new InvalidOperationException("Game time must be mutated on the Unity main thread.");
            }
        }

        private void ThrowIfDisposed()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(UnityGameClock));
            }
        }

        private sealed class PauseHandle : IGamePauseHandle
        {
            private UnityGameClock _owner;
            private int _active = 1;

            public bool IsActive =>
                Volatile.Read(ref _active) != 0;

            public PauseHandle(UnityGameClock owner)
            {
                _owner = owner;
            }

            public void Dispose()
            {
                UnityGameClock owner =
                    Volatile.Read(ref _owner);
                owner?.ReleasePause(this);
            }

            public void Deactivate()
            {
                Interlocked.Exchange(ref _active, 0);
                Interlocked.Exchange(ref _owner, null);
            }
        }
    }
}
