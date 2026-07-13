using System;

namespace UnityArchitect.Core.DependencyInjection
{
    public interface IServiceResolver :
        IDisposable
    {
        object GetService(
            Type serviceType);

        bool TryGetService(
            Type serviceType,
            out object service);
    }
}