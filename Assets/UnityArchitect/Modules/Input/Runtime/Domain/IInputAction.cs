using System;

namespace UnityArchitect.Systems.Input
{
    /// <summary>A single input action exposing its enabled state, phase and Started/Performed/Canceled events.</summary>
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