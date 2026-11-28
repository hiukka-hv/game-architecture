using System;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Core.Modules;

namespace UnityArchitect.Core.Application
{
    /// <summary>
    /// Collects modules and services, then builds the application exactly once. A failed build
    /// seals the builder so partial configuration cannot be reused.
    /// </summary>
    public sealed class ApplicationBuilder
    {
        private bool _buildAttempted;

        public ServiceCollection Services { get; }

        public ModuleCollection Modules { get; }

        public ApplicationBuilder()
        {
            Services = new ServiceCollection();
            Modules = new ModuleCollection();
        }

        public IApplication Build()
        {
            if (_buildAttempted)
            {
                throw new InvalidOperationException(
                    "Application builder has already attempted to build an application.");
            }

            _buildAttempted = true;

            try
            {
                Modules.Build(Services);

                IServiceResolver serviceResolver =
                    Services.Build();

                return new Application(serviceResolver);
            }
            catch
            {
                Services.Seal();
                throw;
            }
        }
    }
}
