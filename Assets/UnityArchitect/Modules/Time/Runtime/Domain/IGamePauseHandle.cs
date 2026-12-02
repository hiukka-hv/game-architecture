using System;

namespace UnityArchitect.Systems.Time
{
    public interface IGamePauseHandle : IDisposable
    {
        bool IsActive { get; }
    }
}
