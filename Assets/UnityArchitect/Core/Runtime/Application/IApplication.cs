using System;

namespace UnityArchitect.Core.Application
{
    public interface IApplication
    {
        IServiceProvider Services { get; }
    }
}