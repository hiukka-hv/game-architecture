using System;

namespace UnityArchitect.Core.Application
{
    public interface IApplication :
        IDisposable
    {
        IServiceProvider Services { get; }
    }
}
