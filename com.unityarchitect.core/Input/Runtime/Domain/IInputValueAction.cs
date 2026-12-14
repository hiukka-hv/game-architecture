using System;

namespace UnityArchitect.Systems.Input
{
    /// <summary>An input action that also exposes a typed value.</summary>
    public interface IInputValueAction<out TValue> :
        IInputAction
    {
        TValue Value { get; }

        event Action<TValue> ValueChanged;
    }
}