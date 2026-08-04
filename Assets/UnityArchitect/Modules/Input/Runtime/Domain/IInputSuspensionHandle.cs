using System;

namespace UnityArchitect.Systems.Input
{
    public interface IInputSuspensionHandle : IDisposable
    {
        bool IsActive { get; }
    }
}
