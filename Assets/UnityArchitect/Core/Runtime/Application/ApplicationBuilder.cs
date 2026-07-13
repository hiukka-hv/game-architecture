using System;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Core.Modules;

namespace UnityArchitect.Core.Application
{
    public sealed class ApplicationBuilder
    {
        private bool _built;

        public ServiceCollection Services { get; }

        public ModuleCollection Modules { get; }

        public ApplicationBuilder()
        {
            Services = new ServiceCollection();
            Modules = new ModuleCollection();
        }

        public IApplication Build()
        {
            if (_built)
            {
                throw new InvalidOperationException(
                    "Application builder has already built an application.");
            }

            Modules.Build(Services);

            IServiceProvider serviceProvider =
                Services.Build();

            _built = true;

            return new Application(serviceProvider);
        }
    }
}