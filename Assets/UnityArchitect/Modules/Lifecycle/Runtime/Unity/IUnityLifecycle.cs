using System;

namespace UnityArchitect.Platforms.Unity.Lifecycle
{
    /// <summary>
    /// Exposes the current Unity application state and main-thread lifecycle
    /// callbacks.
    /// </summary>
    public interface IUnityLifecycle
    {
        bool HasFocus { get; }

        bool IsPaused { get; }

        bool IsQuitting { get; }

        event Action Updated;

        event Action LateUpdated;

        event Action FixedUpdated;

        event Action<bool> FocusChanged;

        event Action<bool> PauseChanged;

        event Action LowMemory;

        event Action Quitting;
    }
}
