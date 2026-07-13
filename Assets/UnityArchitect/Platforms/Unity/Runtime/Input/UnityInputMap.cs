using System;
using System.Collections.Generic;
using UnityEngine.InputSystem;
using UnityArchitect.Systems.Input;

namespace UnityArchitect.Platforms.Unity.Input
{
    internal sealed class UnityInputMap :
        IInputMap
    {
        private readonly InputActionMap _map;
        private readonly IReadOnlyList<IInputAction> _actions;
        private readonly Dictionary<string, UnityInputAction> _actionLookup;
        private readonly Dictionary<string, ValueActionRegistration>
            _valueActionLookup;

        public string Id =>
            _map.name;

        public bool IsEnabled =>
            _map.enabled;

        public IReadOnlyList<IInputAction> Actions =>
            _actions;

        public UnityInputMap(
            InputActionMap map)
        {
            _map = map
                ?? throw new ArgumentNullException(nameof(map));

            _actionLookup =
                new Dictionary<string, UnityInputAction>(
                    StringComparer.Ordinal);

            _valueActionLookup =
                new Dictionary<string, ValueActionRegistration>(
                    StringComparer.Ordinal);

            List<IInputAction> actions =
                new List<IInputAction>(
                    map.actions.Count);

            foreach (InputAction action in map.actions)
            {
                AddAction(
                    action,
                    actions);
            }

            _actions = actions.AsReadOnly();
        }

        public void Enable()
        {
            _map.Enable();
        }

        public void Disable()
        {
            _map.Disable();
        }

        public bool ContainsAction(
            string actionId)
        {
            if (string.IsNullOrWhiteSpace(actionId))
            {
                return false;
            }

            return _actionLookup.ContainsKey(actionId);
        }

        public IInputAction GetAction(
            string actionId)
        {
            return GetRequiredAction(actionId);
        }

        public IInputValueAction<TValue> GetValueAction<TValue>(
            string actionId)
        {
            UnityInputAction action =
                GetRequiredAction(actionId);

            if (_valueActionLookup.TryGetValue(
                    actionId,
                    out ValueActionRegistration registration))
            {
                if (registration.ValueType != typeof(TValue))
                {
                    throw new InvalidOperationException(
                        $"Input action '{actionId}' in map '{Id}' was already " +
                        $"requested as '{registration.ValueType.FullName}' " +
                        $"and cannot also be requested as " +
                        $"'{typeof(TValue).FullName}'.");
                }

                return (IInputValueAction<TValue>)
                    registration.Action;
            }

            UnityInputValueAction<TValue> valueAction =
                new UnityInputValueAction<TValue>(
                    action);

            _valueActionLookup.Add(
                actionId,
                new ValueActionRegistration(
                    typeof(TValue),
                    valueAction));

            return valueAction;
        }

        private void AddAction(
            InputAction action,
            ICollection<IInputAction> actions)
        {
            if (action == null)
            {
                throw new InvalidOperationException(
                    $"Input map '{Id}' contains a null action.");
            }

            if (string.IsNullOrWhiteSpace(action.name))
            {
                throw new InvalidOperationException(
                    $"Input map '{Id}' contains an action without a name.");
            }

            if (_actionLookup.ContainsKey(action.name))
            {
                throw new InvalidOperationException(
                    $"Input map '{Id}' contains duplicate action " +
                    $"'{action.name}'.");
            }

            UnityInputAction wrapper =
                new UnityInputAction(action);

            _actionLookup.Add(
                action.name,
                wrapper);

            actions.Add(wrapper);
        }

        private UnityInputAction GetRequiredAction(
            string actionId)
        {
            ValidateActionId(actionId);

            if (!_actionLookup.TryGetValue(
                    actionId,
                    out UnityInputAction action))
            {
                throw new InvalidOperationException(
                    $"Input action '{actionId}' is not registered " +
                    $"in map '{Id}'.");
            }

            return action;
        }

        private static void ValidateActionId(
            string actionId)
        {
            if (string.IsNullOrWhiteSpace(actionId))
            {
                throw new ArgumentException(
                    "Input action id cannot be null or whitespace.",
                    nameof(actionId));
            }
        }

        private sealed class ValueActionRegistration
        {
            public Type ValueType { get; }

            public IInputAction Action { get; }

            public ValueActionRegistration(
                Type valueType,
                IInputAction action)
            {
                ValueType = valueType
                    ?? throw new ArgumentNullException(nameof(valueType));

                Action = action
                    ?? throw new ArgumentNullException(nameof(action));
            }
        }
    }
}