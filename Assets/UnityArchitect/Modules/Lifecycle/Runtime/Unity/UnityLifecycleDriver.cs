using System;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Lifecycle
{
    [DisallowMultipleComponent]
    internal sealed class UnityLifecycleDriver : MonoBehaviour
    {
        private UnityLifecycle _lifecycle;

        public bool IsInitialized => _lifecycle != null;

        public void Initialize(
            UnityLifecycle lifecycle)
        {
            if (_lifecycle != null)
            {
                throw new InvalidOperationException(
                    "Unity lifecycle driver has already been initialized.");
            }

            _lifecycle = lifecycle
                ?? throw new ArgumentNullException(nameof(lifecycle));
            _lifecycle.Disposed += OnLifecycleDisposed;
            Application.lowMemory += OnLowMemory;
        }

        private void Update()
        {
            _lifecycle?.RaiseUpdate();
        }

        private void LateUpdate()
        {
            _lifecycle?.RaiseLateUpdate();
        }

        private void FixedUpdate()
        {
            _lifecycle?.RaiseFixedUpdate();
        }

        private void OnApplicationFocus(
            bool hasFocus)
        {
            _lifecycle?.RaiseFocusChanged(hasFocus);
        }

        private void OnApplicationPause(
            bool paused)
        {
            _lifecycle?.RaisePauseChanged(paused);
        }

        private void OnApplicationQuit()
        {
            _lifecycle?.RaiseQuitting();
        }

        private void OnLowMemory()
        {
            _lifecycle?.RaiseLowMemory();
        }

        private void OnDestroy()
        {
            UnityLifecycle lifecycle = _lifecycle;
            DisconnectLifecycle();
            lifecycle?.Dispose();
        }

        private void OnLifecycleDisposed()
        {
            DisconnectLifecycle();
        }

        private void DisconnectLifecycle()
        {
            Application.lowMemory -= OnLowMemory;

            if (_lifecycle != null)
            {
                _lifecycle.Disposed -= OnLifecycleDisposed;
            }

            _lifecycle = null;
        }
    }
}
