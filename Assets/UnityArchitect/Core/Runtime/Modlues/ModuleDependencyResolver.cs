using System;
using System.Collections.Generic;

namespace UnityArchitect.Core.Modules
{
    internal sealed class ModuleDependencyResolver
    {
        public IReadOnlyList<IModule> Resolve(
            IReadOnlyList<IModule> modules)
        {
            if (modules == null)
            {
                throw new ArgumentNullException(nameof(modules));
            }

            Dictionary<Type, IModule> moduleMap =
                CreateModuleMap(modules);

            Dictionary<Type, int> inDegrees =
                CreateInDegrees(modules, moduleMap);

            Dictionary<Type, List<Type>> dependents =
                CreateDependents(modules);

            Queue<IModule> queue =
                CreateQueue(modules, inDegrees);

            List<IModule> result =
                new List<IModule>(modules.Count);

            while (queue.Count > 0)
            {
                IModule module = queue.Dequeue();
                Type moduleType = module.GetType();

                result.Add(module);

                foreach (Type dependentType in dependents[moduleType])
                {
                    inDegrees[dependentType]--;

                    if (inDegrees[dependentType] == 0)
                    {
                        queue.Enqueue(moduleMap[dependentType]);
                    }
                }
            }

            if (result.Count != modules.Count)
            {
                throw new InvalidOperationException(
                    "Circular module dependency detected.");
            }

            return result;
        }

        private static Dictionary<Type, IModule> CreateModuleMap(
            IReadOnlyList<IModule> modules)
        {
            Dictionary<Type, IModule> result =
                new Dictionary<Type, IModule>(modules.Count);

            foreach (IModule module in modules)
            {
                if (module == null)
                {
                    throw new InvalidOperationException(
                        "Module collection contains a null module.");
                }

                Type moduleType = module.GetType();

                if (result.ContainsKey(moduleType))
                {
                    throw new InvalidOperationException(
                        $"Module '{moduleType.FullName}' is registered more than once.");
                }

                result.Add(
                    moduleType,
                    module);
            }

            return result;
        }

        private static Dictionary<Type, int> CreateInDegrees(
            IReadOnlyList<IModule> modules,
            Dictionary<Type, IModule> moduleMap)
        {
            Dictionary<Type, int> result =
                new Dictionary<Type, int>(modules.Count);

            foreach (IModule module in modules)
            {
                result.Add(
                    module.GetType(),
                    0);
            }

            foreach (IModule module in modules)
            {
                Type moduleType = module.GetType();

                IReadOnlyList<Type> dependencies =
                    ValidateDependencies(
                        module,
                        moduleMap);

                result[moduleType] = dependencies.Count;
            }

            return result;
        }

        private static Dictionary<Type, List<Type>> CreateDependents(
            IReadOnlyList<IModule> modules)
        {
            Dictionary<Type, List<Type>> result =
                new Dictionary<Type, List<Type>>(modules.Count);

            foreach (IModule module in modules)
            {
                result.Add(
                    module.GetType(),
                    new List<Type>());
            }

            foreach (IModule module in modules)
            {
                foreach (Type dependencyType in module.Dependencies)
                {
                    result[dependencyType].Add(
                        module.GetType());
                }
            }

            return result;
        }

        private static Queue<IModule> CreateQueue(
            IReadOnlyList<IModule> modules,
            Dictionary<Type, int> inDegrees)
        {
            Queue<IModule> result =
                new Queue<IModule>();

            foreach (IModule module in modules)
            {
                if (inDegrees[module.GetType()] == 0)
                {
                    result.Enqueue(module);
                }
            }

            return result;
        }

        private static IReadOnlyList<Type> ValidateDependencies(
            IModule module,
            Dictionary<Type, IModule> moduleMap)
        {
            Type moduleType = module.GetType();
            IReadOnlyList<Type> dependencies = module.Dependencies;

            if (dependencies == null)
            {
                throw new InvalidOperationException(
                    $"Module '{moduleType.FullName}' does not provide a dependency collection.");
            }

            HashSet<Type> uniqueDependencies =
                new HashSet<Type>();

            foreach (Type dependencyType in dependencies)
            {
                if (dependencyType == null)
                {
                    throw new InvalidOperationException(
                        $"Module '{moduleType.FullName}' contains a null dependency.");
                }

                if (!uniqueDependencies.Add(dependencyType))
                {
                    throw new InvalidOperationException(
                        $"Module '{moduleType.FullName}' declares dependency " +
                        $"'{dependencyType.FullName}' more than once.");
                }

                if (!moduleMap.ContainsKey(dependencyType))
                {
                    throw new InvalidOperationException(
                        $"Module '{moduleType.FullName}' depends on missing module " +
                        $"'{dependencyType.FullName}'.");
                }
            }

            return dependencies;
        }
    }
}