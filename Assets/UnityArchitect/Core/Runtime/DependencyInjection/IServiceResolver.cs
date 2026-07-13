using System;

namespace UnityArchitect.Core.DependencyInjection
{
    internal interface IServiceResolver :
        IServiceProvider,
        IDisposable
    {
        bool TryGetService(
            Type serviceType,
            out object service);
    }
}
