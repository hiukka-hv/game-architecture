using System;

namespace UnityArchitect.Platforms.Unity.Lifecycle
{
    internal sealed class UnityLifecycle :
        IUnityLifecycle,
        IDisposable
    {
        private bool _disposed;

        public event Action Updated;

        public event Action LateUpdated;

        public event Action FixedUpdated;

        public event Action<bool> FocusChanged;

        public event Action<bool> PauseChanged;

        public event Action Quitting;

        public void RaiseUpdate()
        {
            if (_disposed)
            {
                return;
            }

            Updated?.Invoke();
        }

        public void RaiseLateUpdate()
        {
            if (_disposed)
            {
                return;
            }

            LateUpdated?.Invoke();
        }

        public void RaiseFixedUpdate()
        {
            if (_disposed)
            {
                return;
            }

            FixedUpdated?.Invoke();
        }

        public void RaiseFocusChanged(
            bool hasFocus)
        {
            if (_disposed)
            {
                return;
            }

            FocusChanged?.Invoke(hasFocus);
        }

        public void RaisePauseChanged(
            bool paused)
        {
            if (_disposed)
            {
                return;
            }

            PauseChanged?.Invoke(paused);
        }

        public void RaiseQuitting()
        {
            if (_disposed)
            {
                return;
            }

            Quitting?.Invoke();
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            Updated = null;
            LateUpdated = null;
            FixedUpdated = null;
            FocusChanged = null;
            PauseChanged = null;
            Quitting = null;
            _disposed = true;
        }
    }
}
