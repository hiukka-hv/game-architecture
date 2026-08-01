using System;

namespace UnityArchitect.Systems.Input
{
    public interface IInputValueAction<out TValue> :
        IInputAction
    {
        TValue Value { get; }

        event Action<TValue> ValueChanged;
    }
}