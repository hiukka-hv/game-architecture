using System;

namespace UnityArchitect.Platforms.Unity.Lifecycle
{
    internal sealed class UnityLifecycle : IUnityLifecycle
    {
        public event Action Updated;

        public event Action LateUpdated;

        public event Action FixedUpdated;

        public event Action<bool> FocusChanged;

        public event Action<bool> PauseChanged;

        public event Action Quitting;

        public void RaiseUpdate()
        {
            Updated?.Invoke();
        }

        public void RaiseLateUpdate()
        {
            LateUpdated?.Invoke();
        }

        public void RaiseFixedUpdate()
        {
            FixedUpdated?.Invoke();
        }

        public void RaiseFocusChanged(
            bool hasFocus)
        {
            FocusChanged?.Invoke(hasFocus);
        }

        public void RaisePauseChanged(
            bool paused)
        {
            PauseChanged?.Invoke(paused);
        }

        public void RaiseQuitting()
        {
            Quitting?.Invoke();
        }
    }
}