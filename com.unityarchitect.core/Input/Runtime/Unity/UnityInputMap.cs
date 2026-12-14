using System;
using System.Collections.Generic;
using UnityEngine.InputSystem;
using UnityArchitect.Systems.Input;

namespace UnityArchitect.Platforms.Unity.Input
{
    internal sealed class UnityInputMap :
        IInputMap,
        IDisposable
    {
        private readonly InputActionMap _map;
        private readonly string _id;
        private readonly IReadOnlyList<IInputAction> _actions;
        private readonly Dictionary<string, UnityInputAction> _actionLookup;
        private readonly Dictionary<string, ValueActionRegistration>
            _valueActionLookup;
        private bool _disposed;

        public string Id =>
            _id;

        public bool IsEnabled
        {
            get
            {
                ThrowIfDisposed();
                return _map.enabled;
            }
        }

        public IReadOnlyList<IInputAction> Actions
        {
            get
            {
                ThrowIfDisposed();
                return _actions;
            }
        }

        public UnityInputMap(
            InputActionMap map)
        {
            _map = map
                ?? throw new ArgumentNullException(nameof(map));

            _id = map.name;

            _actionLookup =
                new Dictionary<string, UnityInputAction>(
                    StringComparer.Ordinal);

            _valueActionLookup =
                new Dictionary<string, ValueActionRegistration>(
                    StringComparer.Ordinal);

            List<IInputAction> actions =
                new List<IInputAction>(
                    map.actions.Count);

            ValidateActions(map);

            try
            {
                foreach (InputAction action in map.actions)
                {
                    AddAction(
                        action,
                        actions);
                }
            }
            catch (Exception constructionException)
            {
                RollbackActions(actions, constructionException);
                throw;
            }

            _actions = actions.AsReadOnly();
        }

        /// <summary>Disposes created actions; throws an aggregate only when the cleanup itself failed.</summary>
        private void RollbackActions(List<IInputAction> actions, Exception constructionException)
        {
            List<Exception> exceptions =
                new List<Exception>
                {
                    constructionException
                };

            for (int index = actions.Count - 1;
                 index >= 0;
                 index--)
            {
                try
                {
                    (actions[index] as IDisposable)?.Dispose();
                }
                catch (Exception cleanupException)
                {
                    exceptions.Add(cleanupException);
                }
            }

            _actionLookup.Clear();

            if (exceptions.Count > 1)
            {
                throw new AggregateException(
                    $"Input map '{_id}' failed to initialize and one or more " +
                    "created actions also failed to clean up.",
                    exceptions);
            }
        }

        private static void ValidateActions(
            InputActionMap map)
        {
            HashSet<string> actionIds =
                new HashSet<string>(
                    StringComparer.Ordinal);

            foreach (InputAction action in map.actions)
            {
                if (action == null)
                {
                    throw new InvalidOperationException(
                        $"Input map '{map.name}' contains a null action.");
                }

                if (string.IsNullOrWhiteSpace(action.name))
                {
                    throw new InvalidOperationException(
                        $"Input map '{map.name}' contains an action without " +
                        "a name.");
                }

                if (!actionIds.Add(action.name))
                {
                    throw new InvalidOperationException(
                        $"Input map '{map.name}' contains duplicate action " +
                        $"'{action.name}'.");
                }
            }
        }

        public void Enable()
        {
            ThrowIfDisposed();
            _map.Enable();
        }

        public void Disable()
        {
            ThrowIfDisposed();
            _map.Disable();
        }

        public bool ContainsAction(
            string actionId)
        {
            ThrowIfDisposed();

            if (string.IsNullOrWhiteSpace(actionId))
            {
                return false;
            }

            return _actionLookup.ContainsKey(actionId);
        }

        public IInputAction GetAction(
            string actionId)
        {
            ThrowIfDisposed();
            return GetRequiredAction(actionId);
        }

        public bool TryGetAction(
            string actionId,
            out IInputAction action)
        {
            ThrowIfDisposed();

            action = null;

            if (string.IsNullOrWhiteSpace(actionId) ||
                !_actionLookup.TryGetValue(
                    actionId,
                    out UnityInputAction unityAction))
            {
                return false;
            }

            action = unityAction;
            return true;
        }

        public bool TryGetValueAction<TValue>(
            string actionId,
            out IInputValueAction<TValue> action)
        {
            ThrowIfDisposed();

            action = null;

            if (string.IsNullOrWhiteSpace(actionId) ||
                !_actionLookup.ContainsKey(actionId))
            {
                return false;
            }

            action = GetValueAction<TValue>(actionId);
            return true;
        }

        public IInputValueAction<TValue> GetValueAction<TValue>(
            string actionId)
        {
            ThrowIfDisposed();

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

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            Exception disposeException = null;

            try
            {
                _map.Disable();
            }
            catch (Exception exception)
            {
                disposeException = exception;
            }

            foreach (ValueActionRegistration registration in
                     _valueActionLookup.Values)
            {
                DisposeCollecting(registration.Action as IDisposable, ref disposeException);
            }

            foreach (UnityInputAction action in
                     _actionLookup.Values)
            {
                DisposeCollecting(action, ref disposeException);
            }

            _valueActionLookup.Clear();
            _actionLookup.Clear();
            _disposed = true;

            if (disposeException != null)
            {
                throw disposeException;
            }
        }

        private static void DisposeCollecting(IDisposable disposable, ref Exception disposeException)
        {
            try
            {
                disposable?.Dispose();
            }
            catch (Exception exception)
            {
                disposeException = disposeException == null
                    ? exception
                    : new AggregateException(
                        disposeException,
                        exception);
            }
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

        private void ThrowIfDisposed()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(
                    nameof(UnityInputMap));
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
