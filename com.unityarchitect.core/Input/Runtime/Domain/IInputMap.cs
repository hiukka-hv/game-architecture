using System.Collections.Generic;

namespace UnityArchitect.Systems.Input
{
    /// <summary>A named group of input actions that can be enabled or disabled together.</summary>
    public interface IInputMap
    {
        string Id { get; }

        bool IsEnabled { get; }

        IReadOnlyList<IInputAction> Actions { get; }

        void Enable();

        void Disable();

        bool ContainsAction(
            string actionId);

        bool TryGetAction(
            string actionId,
            out IInputAction action);

        IInputAction GetAction(
            string actionId);

        bool TryGetValueAction<TValue>(
            string actionId,
            out IInputValueAction<TValue> action);

        IInputValueAction<TValue> GetValueAction<TValue>(
            string actionId);
    }
}
