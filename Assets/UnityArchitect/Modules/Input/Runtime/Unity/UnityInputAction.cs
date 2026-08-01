using System;
using UnityEngine.InputSystem;
using SystemInputActionPhase =
    UnityArchitect.Systems.Input.InputActionPhase;
using UnityInputActionPhase =
    UnityEngine.InputSystem.InputActionPhase;

namespace UnityArchitect.Platforms.Unity.Input
{
    internal sealed class UnityInputAction :
        Systems.Input.IInputAction,
        IDisposable
    {
        private readonly InputAction _action;
        private readonly string _id;
        private bool _disposed;

        public string Id =>
            _id;

        public bool IsEnabled
        {
            get
            {
                ThrowIfDisposed();
                return _action.enabled;
            }
        }

        public SystemInputActionPhase Phase
        {
            get
            {
                ThrowIfDisposed();
                return ConvertPhase(_action.phase);
            }
        }

        internal InputAction UnityAction
        {
            get
            {
                ThrowIfDisposed();
                return _action;
            }
        }

        public event Action Started;

        public event Action Performed;

        public event Action Canceled;

        public UnityInputAction(
            InputAction action)
        {
            _action = action
                ?? throw new ArgumentNullException(nameof(action));

            _id = action.name;

            _action.started += OnStarted;
            _action.performed += OnPerformed;
            _action.canceled += OnCanceled;
        }

        private void OnStarted(
            InputAction.CallbackContext context)
        {
            Started?.Invoke();
        }

        private void OnPerformed(
            InputAction.CallbackContext context)
        {
            Performed?.Invoke();
        }

        private void OnCanceled(
            InputAction.CallbackContext context)
        {
            Canceled?.Invoke();
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _action.started -= OnStarted;
            _action.performed -= OnPerformed;
            _action.canceled -= OnCanceled;

            Started = null;
            Performed = null;
            Canceled = null;
            _disposed = true;
        }

        private void ThrowIfDisposed()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(
                    nameof(UnityInputAction));
            }
        }

        private static SystemInputActionPhase ConvertPhase(
            UnityInputActionPhase phase)
        {
            switch (phase)
            {
                case UnityInputActionPhase.Disabled:
                    return SystemInputActionPhase.Disabled;

                case UnityInputActionPhase.Waiting:
                    return SystemInputActionPhase.Waiting;

                case UnityInputActionPhase.Started:
                    return SystemInputActionPhase.Started;

                case UnityInputActionPhase.Performed:
                    return SystemInputActionPhase.Performed;

                case UnityInputActionPhase.Canceled:
                    return SystemInputActionPhase.Canceled;

                default:
                    throw new ArgumentOutOfRangeException(
                        nameof(phase),
                        phase,
                        "Unsupported Unity input action phase.");
            }
        }
    }
}
