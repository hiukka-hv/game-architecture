using System;

namespace UnityArchitect.Systems.Input
{
    /// <summary>Lease that keeps input suspended until it is disposed.</summary>
    public interface IInputSuspensionHandle : IDisposable
    {
        bool IsActive { get; }
    }
}
