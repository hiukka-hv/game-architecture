using System;

namespace UnityArchitect.Systems.Input
{
    public interface IInputAction
    {
        string Id { get; }

        bool IsEnabled { get; }

        InputActionPhase Phase { get; }

        event Action Started;

        event Action Performed;

        event Action Canceled;
    }
}