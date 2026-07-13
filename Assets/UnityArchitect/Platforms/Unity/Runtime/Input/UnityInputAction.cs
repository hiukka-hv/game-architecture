using System;
using UnityEngine.InputSystem;
using SystemInputActionPhase =
    UnityArchitect.Systems.Input.InputActionPhase;
using UnityInputActionPhase =
    UnityEngine.InputSystem.InputActionPhase;

namespace UnityArchitect.Platforms.Unity.Input
{
    internal sealed class UnityInputAction :
        Systems.Input.IInputAction
    {
        private readonly InputAction _action;

        public string Id =>
            _action.name;

        public bool IsEnabled =>
            _action.enabled;

        public SystemInputActionPhase Phase =>
            ConvertPhase(_action.phase);

        internal InputAction UnityAction =>
            _action;

        public event Action Started;

        public event Action Performed;

        public event Action Canceled;

        public UnityInputAction(
            InputAction action)
        {
            _action = action
                ?? throw new ArgumentNullException(nameof(action));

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