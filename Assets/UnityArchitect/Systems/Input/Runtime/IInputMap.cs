using System.Collections.Generic;

namespace UnityArchitect.Systems.Input
{
    public interface IInputMap
    {
        string Id { get; }

        bool IsEnabled { get; }

        IReadOnlyList<IInputAction> Actions { get; }

        void Enable();

        void Disable();

        bool ContainsAction(
            string actionId);

        IInputAction GetAction(
            string actionId);

        IInputValueAction<TValue> GetValueAction<TValue>(
            string actionId);
    }
}