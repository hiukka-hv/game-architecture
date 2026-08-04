using System;

namespace UnityArchitect.Systems.Input
{
    public interface IInputMapHandle : IDisposable
    {
        string MapId { get; }

        bool IsActive { get; }
    }
}
