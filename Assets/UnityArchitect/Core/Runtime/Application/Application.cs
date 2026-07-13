using System;
using UnityArchitect.Core.DependencyInjection;

namespace UnityArchitect.Core.Application
{
    internal sealed class Application : IApplication
    {
        private readonly IServiceResolver _serviceResolver;

        public IServiceProvider Services { get; }

        internal Application(
            IServiceResolver serviceResolver)
        {
            _serviceResolver = serviceResolver
                ?? throw new ArgumentNullException(
                    nameof(serviceResolver));

            Services = serviceResolver;
        }

        public void Dispose()
        {
            _serviceResolver.Dispose();
        }
    }
}
