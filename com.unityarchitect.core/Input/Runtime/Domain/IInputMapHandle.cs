using System;

namespace UnityArchitect.Systems.Input
{
    /// <summary>Lease that keeps an input map enabled until it is disposed.</summary>
    public interface IInputMapHandle : IDisposable
    {
        string MapId { get; }

        bool IsActive { get; }
    }
}
