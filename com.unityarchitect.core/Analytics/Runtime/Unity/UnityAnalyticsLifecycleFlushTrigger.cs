using System;
using System.Collections.Generic;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Lifecycle;
using UnityArchitect.Systems.Analytics;

namespace UnityArchitect.Platforms.Unity.Analytics
{
    /// <summary>
    /// Requests a flush when the app goes to the background, runs low on memory or quits, and every
    /// flush interval while it runs. Main thread only; disposing unsubscribes from the lifecycle.
    /// </summary>
    internal sealed class UnityAnalyticsLifecycleFlushTrigger :
        IAnalyticsFlushTrigger,
        IDisposable
    {
        private readonly IUnityLifecycle _lifecycle;
        private readonly List<Action> _unsubscribeActions = new List<Action>();
        private readonly double _intervalSeconds;
        private readonly Func<double> _clock;
        private double _lastRequestTime;
        private bool _isBackgrounded;
        private bool _disposed;

        public event Action FlushRequested;

        public bool IsBackgrounded => _lifecycle.IsPaused || !_lifecycle.HasFocus;

        public UnityAnalyticsLifecycleFlushTrigger(
            IUnityLifecycle lifecycle,
            float intervalSeconds = 0f,
            Func<double> clock = null)
        {
            _lifecycle = lifecycle
                ?? throw new ArgumentNullException(nameof(lifecycle));
            _intervalSeconds = intervalSeconds;
            _clock = clock ?? (() => Time.realtimeSinceStartupAsDouble);
            _lastRequestTime = _clock();
            _isBackgrounded = lifecycle.IsPaused || !lifecycle.HasFocus;

            try
            {
                _unsubscribeActions.Add(() => _lifecycle.PauseChanged -= HandlePauseChanged);
                _lifecycle.PauseChanged += HandlePauseChanged;
                _unsubscribeActions.Add(() => _lifecycle.FocusChanged -= HandleFocusChanged);
                _lifecycle.FocusChanged += HandleFocusChanged;
                _unsubscribeActions.Add(() => _lifecycle.LowMemory -= HandleLowMemory);
                _lifecycle.LowMemory += HandleLowMemory;
                _unsubscribeActions.Add(() => _lifecycle.Quitting -= HandleQuitting);
                _lifecycle.Quitting += HandleQuitting;
                if (_intervalSeconds > 0d)
                {
                    _unsubscribeActions.Add(() => _lifecycle.Updated -= HandleUpdated);
                    _lifecycle.Updated += HandleUpdated;
                }
            }
            catch (Exception constructionFailure)
            {
                _disposed = true;
                List<Exception> failures = Unsubscribe();
                if (failures.Count > 0)
                {
                    failures.Insert(0, constructionFailure);
                    throw new AggregateException("Analytics lifecycle subscription rollback failed.", failures);
                }

                throw;
            }
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            FlushRequested = null;
            List<Exception> failures = Unsubscribe();
            if (failures.Count > 0)
            {
                throw new AggregateException("Analytics lifecycle cleanup failed.", failures);
            }
        }

        private List<Exception> Unsubscribe()
        {
            var failures = new List<Exception>();
            for (int index = _unsubscribeActions.Count - 1; index >= 0; index--)
            {
                try
                {
                    _unsubscribeActions[index]();
                }
                catch (Exception exception)
                {
                    failures.Add(exception);
                }
            }

            _unsubscribeActions.Clear();
            return failures;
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

        private void HandleUpdated()
        {
            if (!_isBackgrounded && _clock() - _lastRequestTime >= _intervalSeconds)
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
            _lastRequestTime = _clock();
            Action handlersSnapshot = FlushRequested;
            if (_disposed || handlersSnapshot == null)
            {
                return;
            }

            Delegate[] handlers = handlersSnapshot.GetInvocationList();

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
