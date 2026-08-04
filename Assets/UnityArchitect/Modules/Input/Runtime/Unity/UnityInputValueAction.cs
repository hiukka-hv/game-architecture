using System;
using UnityArchitect.Systems.Input;

namespace UnityArchitect.Platforms.Unity.Input
{
    internal sealed class UnityInputValueAction<TValue> :
        IInputValueAction<TValue>,
        IDisposable
    {
        private readonly UnityInputAction _action;
        private bool _disposed;

        public string Id =>
            _action.Id;

        public bool IsEnabled =>
            _action.IsEnabled;

        public InputActionPhase Phase =>
            _action.Phase;

        public TValue Value =>
            UnityInputValueReader.ReadValue<TValue>(
                _action.UnityAction);

        public event Action Started
        {
            add
            {
                ThrowIfDisposed();
                _action.Started += value;
            }
            remove
            {
                if (!_disposed)
                {
                    _action.Started -= value;
                }
            }
        }

        public event Action Performed
        {
            add
            {
                ThrowIfDisposed();
                _action.Performed += value;
            }
            remove
            {
                if (!_disposed)
                {
                    _action.Performed -= value;
                }
            }
        }

        public event Action Canceled
        {
            add
            {
                ThrowIfDisposed();
                _action.Canceled += value;
            }
            remove
            {
                if (!_disposed)
                {
                    _action.Canceled -= value;
                }
            }
        }

        public event Action<TValue> ValueChanged;

        public UnityInputValueAction(
            UnityInputAction action)
        {
            _action = action
                ?? throw new ArgumentNullException(nameof(action));

            _action.UnityAction.started += OnValueChanged;
            _action.UnityAction.performed += OnValueChanged;
            _action.UnityAction.canceled += OnValueChanged;
        }

        private void OnValueChanged(
            UnityEngine.InputSystem.InputAction.CallbackContext context)
        {
            ValueChanged?.Invoke(
                UnityInputValueReader.ReadValue<TValue>(context));
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _action.UnityAction.started -= OnValueChanged;
            _action.UnityAction.performed -= OnValueChanged;
            _action.UnityAction.canceled -= OnValueChanged;

            ValueChanged = null;
            _disposed = true;
        }

        private void ThrowIfDisposed()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(
                    GetType().FullName);
            }
        }
    }
}
