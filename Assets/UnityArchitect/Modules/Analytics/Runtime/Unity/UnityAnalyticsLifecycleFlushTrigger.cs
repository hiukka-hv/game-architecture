using System;
using UnityArchitect.Platforms.Unity.Lifecycle;
using UnityArchitect.Systems.Analytics;

namespace UnityArchitect.Platforms.Unity.Analytics
{
    internal sealed class UnityAnalyticsLifecycleFlushTrigger :
        IAnalyticsFlushTrigger,
        IDisposable
    {
        private readonly IUnityLifecycle _lifecycle;
        private bool _isBackgrounded;
        private bool _disposed;

        public event Action FlushRequested;

        public UnityAnalyticsLifecycleFlushTrigger(
            IUnityLifecycle lifecycle)
        {
            _lifecycle = lifecycle
                ?? throw new ArgumentNullException(nameof(lifecycle));
            _isBackgrounded = lifecycle.IsPaused || !lifecycle.HasFocus;

            _lifecycle.PauseChanged += HandlePauseChanged;
            _lifecycle.FocusChanged += HandleFocusChanged;
            _lifecycle.LowMemory += HandleLowMemory;
            _lifecycle.Quitting += HandleQuitting;
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _lifecycle.PauseChanged -= HandlePauseChanged;
            _lifecycle.FocusChanged -= HandleFocusChanged;
            _lifecycle.LowMemory -= HandleLowMemory;
            _lifecycle.Quitting -= HandleQuitting;
            FlushRequested = null;
        }

        private void HandlePauseChanged(bool paused)
        {
            EvaluateBackgroundState(paused, _lifecycle.HasFocus);
        }

        private void HandleFocusChanged(bool hasFocus)
        {
            EvaluateBackgroundState(_lifecycle.IsPaused, hasFocus);
        }

        private void EvaluateBackgroundState(bool paused, bool hasFocus)
        {
            if (_disposed)
            {
                return;
            }

            bool backgrounded = paused || !hasFocus;

            if (backgrounded == _isBackgrounded)
            {
                return;
            }

            _isBackgrounded = backgrounded;

            if (backgrounded)
            {
                InvokeSafely();
            }
        }

        private void HandleLowMemory()
        {
            InvokeSafely();
        }

        private void HandleQuitting()
        {
            InvokeSafely();
        }

        private void InvokeSafely()
        {
            if (_disposed || FlushRequested == null)
            {
                return;
            }

            Delegate[] handlers = FlushRequested.GetInvocationList();

            for (int index = 0; index < handlers.Length; index++)
            {
                try
                {
                    ((Action)handlers[index]).Invoke();
                }
                catch
                {
                    // Lifecycle observers cannot corrupt the Unity driver.
                }
            }
        }
    }
}
