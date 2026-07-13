using System;
using UnityArchitect.Systems.Input;

namespace UnityArchitect.Platforms.Unity.Input
{
    internal sealed class UnityInputValueAction<TValue> :
        IInputValueAction<TValue>
    {
        private readonly UnityInputAction _action;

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
            add => _action.Started += value;
            remove => _action.Started -= value;
        }

        public event Action Performed
        {
            add => _action.Performed += value;
            remove => _action.Performed -= value;
        }

        public event Action Canceled
        {
            add => _action.Canceled += value;
            remove => _action.Canceled -= value;
        }

        public event Action<TValue> ValueChanged;

        public UnityInputValueAction(
            UnityInputAction action)
        {
            _action = action
                ?? throw new ArgumentNullException(nameof(action));

            _action.Started += OnValueChanged;
            _action.Performed += OnValueChanged;
            _action.Canceled += OnValueChanged;
        }

        private void OnValueChanged()
        {
            ValueChanged?.Invoke(Value);
        }
    }
}