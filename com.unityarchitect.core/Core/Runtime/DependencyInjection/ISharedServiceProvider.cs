using System;

namespace UnityArchitect.Core.DependencyInjection
{
    /// <summary>Provider of the services owned by the shared (persistent) scene scope, for consumers built in another scope.</summary>
    public interface ISharedServiceProvider : IServiceProvider
    {
    }
}
