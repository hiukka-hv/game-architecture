using System;

namespace UnityArchitect.Platforms.Unity.Lifecycle
{
    public interface IUnityLifecycle
    {
        event Action Updated;

        event Action LateUpdated;

        event Action FixedUpdated;

        event Action<bool> FocusChanged;

        event Action<bool> PauseChanged;

        event Action Quitting;
    }
}