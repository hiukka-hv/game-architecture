using System;

namespace UnityArchitect.Core.Application
{
    internal sealed class Application : IApplication
    {
        public IServiceProvider Services { get; }

        internal Application(
            IServiceProvider services)
        {
            Services = services
                ?? throw new ArgumentNullException(nameof(services));
        }
    }
}