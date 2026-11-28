using System;

namespace UnityArchitect.Core.DependencyInjection
{
    internal interface IServiceResolver :
        IServiceScope
    {
        bool TryGetService(
            Type serviceType,
            out object service);
    }
}
