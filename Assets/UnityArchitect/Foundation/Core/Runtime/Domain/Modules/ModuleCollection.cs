using System;
using System.Collections.Generic;
using UnityArchitect.Core.DependencyInjection;

namespace UnityArchitect.Core.Modules
{
    /// <summary>
    /// Modules for one application or child scope. Build orders them by declared dependencies,
    /// publishes an <see cref="IModuleCatalog"/> and lets each module configure services once.
    /// </summary>
    /// <remarks>
    /// A child scope that builds its own modules registers its own catalog, which hides the
    /// application catalog for resolutions inside that scope.
    /// </remarks>
    public sealed class ModuleCollection
    {
        private static readonly ModuleDependencyResolver Resolver =
            new ModuleDependencyResolver();

        private readonly List<IModule> _modules;
        private readonly HashSet<Type> _moduleTypes;

        private bool _built;

        public ModuleCollection()
        {
            _modules = new List<IModule>();
            _moduleTypes = new HashSet<Type>();
        }

        public ModuleCollection Add(
            IModule module)
        {
            EnsureNotBuilt();

            if (module == null)
            {
                throw new ArgumentNullException(nameof(module));
            }

            Type moduleType = module.GetType();

            if (!_moduleTypes.Add(moduleType))
            {
                throw new InvalidOperationException(
                    $"Module '{moduleType.FullName}' is already registered.");
            }

            _modules.Add(module);

            return this;
        }

        /// <summary>
        /// Resolves module order and configures <paramref name="services"/>. Can run only once.
        /// </summary>
        public void Build(
            ServiceCollection services)
        {
            EnsureNotBuilt();

            if (services == null)
            {
                throw new ArgumentNullException(nameof(services));
            }

            _built = true;

            IReadOnlyList<ResolvedModule> orderedModules =
                Resolver.Resolve(_modules);

            services.AddSingleton<IModuleCatalog>(
                new ModuleCatalog(orderedModules));

            foreach (ResolvedModule resolvedModule in orderedModules)
            {
                try
                {
                    resolvedModule.Module.ConfigureServices(services);
                }
                catch (Exception exception)
                {
                    throw new InvalidOperationException(
                        $"Module '{resolvedModule.ModuleType.FullName}' " +
                        "failed to configure services.",
                        exception);
                }
            }
        }

        private void EnsureNotBuilt()
        {
            if (_built)
            {
                throw new InvalidOperationException(
                    "Module collection has already been built.");
            }
        }
    }
}
