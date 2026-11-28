using System;
using System.Collections.Generic;

namespace UnityArchitect.Core.Modules
{
    /// <summary>
    /// Read-only record of the modules a scope was built from, in resolved order, with their
    /// declared dependencies.
    /// </summary>
    public interface IModuleCatalog
    {
        IReadOnlyList<ModuleRegistration> Modules { get; }

        bool Contains(Type moduleType);
    }

    public sealed class ModuleRegistration
    {
        public int Order { get; }
        public Type ModuleType { get; }
        public IReadOnlyList<Type> Dependencies { get; }

        internal ModuleRegistration(
            int order,
            Type moduleType,
            IReadOnlyList<Type> dependencies)
        {
            Order = order;
            ModuleType = moduleType
                ?? throw new ArgumentNullException(nameof(moduleType));

            if (dependencies == null)
            {
                throw new ArgumentNullException(nameof(dependencies));
            }

            Type[] dependencySnapshot =
                new Type[dependencies.Count];

            for (int index = 0;
                 index < dependencies.Count;
                 index++)
            {
                dependencySnapshot[index] = dependencies[index];
            }

            Dependencies = Array.AsReadOnly(dependencySnapshot);
        }
    }

    internal sealed class ModuleCatalog : IModuleCatalog
    {
        private readonly ModuleRegistration[] _modules;
        private readonly IReadOnlyList<ModuleRegistration>
            _readOnlyModules;
        private readonly HashSet<Type> _moduleTypes;

        public IReadOnlyList<ModuleRegistration> Modules =>
            _readOnlyModules;

        public ModuleCatalog(
            IReadOnlyList<ResolvedModule> orderedModules)
        {
            if (orderedModules == null)
            {
                throw new ArgumentNullException(nameof(orderedModules));
            }

            _modules = new ModuleRegistration[orderedModules.Count];
            _readOnlyModules = Array.AsReadOnly(_modules);
            _moduleTypes = new HashSet<Type>();

            for (int index = 0; index < orderedModules.Count; index++)
            {
                ResolvedModule module = orderedModules[index]
                    ?? throw new InvalidOperationException(
                        "Ordered module collection contains a null module.");
                Type moduleType = module.ModuleType;
                IReadOnlyList<Type> sourceDependencies =
                    module.Dependencies;
                Type[] dependencies =
                    new Type[sourceDependencies.Count];

                for (int dependencyIndex = 0;
                     dependencyIndex < sourceDependencies.Count;
                     dependencyIndex++)
                {
                    dependencies[dependencyIndex] =
                        sourceDependencies[dependencyIndex];
                }

                _modules[index] = new ModuleRegistration(
                    index,
                    moduleType,
                    dependencies);
                _moduleTypes.Add(moduleType);
            }
        }

        public bool Contains(Type moduleType)
        {
            if (moduleType == null)
            {
                throw new ArgumentNullException(nameof(moduleType));
            }

            return _moduleTypes.Contains(moduleType);
        }
    }
}
