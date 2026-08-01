using System;
using System.Collections.Generic;

namespace UnityArchitect.Core.Modules
{
    internal sealed class ResolvedModule
    {
        public IModule Module { get; }
        public Type ModuleType { get; }
        public IReadOnlyList<Type> Dependencies { get; }

        public ResolvedModule(
            IModule module,
            Type moduleType,
            Type[] dependencies)
        {
            Module = module
                ?? throw new ArgumentNullException(nameof(module));
            ModuleType = moduleType
                ?? throw new ArgumentNullException(nameof(moduleType));
            Dependencies = dependencies
                ?? throw new ArgumentNullException(nameof(dependencies));
        }
    }

    internal sealed class ModuleDependencyResolver
    {
        public IReadOnlyList<ResolvedModule> Resolve(
            IReadOnlyList<IModule> modules)
        {
            if (modules == null)
            {
                throw new ArgumentNullException(nameof(modules));
            }

            List<ResolvedModule> snapshots =
                CaptureModules(modules);
            Dictionary<Type, ResolvedModule> moduleMap =
                CreateModuleMap(snapshots);

            ValidateDependencies(snapshots, moduleMap);

            Dictionary<Type, int> inDegrees =
                CreateInDegrees(snapshots);
            Dictionary<Type, List<Type>> dependents =
                CreateDependents(snapshots);
            Queue<ResolvedModule> queue =
                CreateQueue(snapshots, inDegrees);
            List<ResolvedModule> result =
                new List<ResolvedModule>(snapshots.Count);

            while (queue.Count > 0)
            {
                ResolvedModule module = queue.Dequeue();
                result.Add(module);

                foreach (Type dependentType in
                         dependents[module.ModuleType])
                {
                    inDegrees[dependentType]--;

                    if (inDegrees[dependentType] == 0)
                    {
                        queue.Enqueue(moduleMap[dependentType]);
                    }
                }
            }

            if (result.Count != snapshots.Count)
            {
                throw new InvalidOperationException(
                    BuildCircularDependencyMessage(
                        snapshots,
                        moduleMap));
            }

            return result;
        }

        private static List<ResolvedModule> CaptureModules(
            IReadOnlyList<IModule> modules)
        {
            List<ResolvedModule> result =
                new List<ResolvedModule>(modules.Count);
            HashSet<Type> moduleTypes = new HashSet<Type>();

            for (int index = 0; index < modules.Count; index++)
            {
                IModule module = modules[index]
                    ?? throw new InvalidOperationException(
                        $"Module collection contains a null module at " +
                        $"index {index}.");
                Type moduleType = module.GetType();

                if (!moduleTypes.Add(moduleType))
                {
                    throw new InvalidOperationException(
                        $"Module '{moduleType.FullName}' is registered " +
                        "more than once.");
                }

                IReadOnlyList<Type> sourceDependencies;

                try
                {
                    sourceDependencies = module.Dependencies;
                }
                catch (Exception exception)
                {
                    throw new InvalidOperationException(
                        $"Module '{moduleType.FullName}' failed to provide " +
                        "its dependency collection.",
                        exception);
                }

                if (sourceDependencies == null)
                {
                    throw new InvalidOperationException(
                        $"Module '{moduleType.FullName}' does not provide " +
                        "a dependency collection.");
                }

                Type[] dependencies =
                    new Type[sourceDependencies.Count];
                HashSet<Type> uniqueDependencies =
                    new HashSet<Type>();

                for (int dependencyIndex = 0;
                     dependencyIndex < sourceDependencies.Count;
                     dependencyIndex++)
                {
                    Type dependencyType =
                        sourceDependencies[dependencyIndex];

                    if (dependencyType == null)
                    {
                        throw new InvalidOperationException(
                            $"Module '{moduleType.FullName}' contains a " +
                            $"null dependency at index {dependencyIndex}.");
                    }

                    if (!uniqueDependencies.Add(dependencyType))
                    {
                        throw new InvalidOperationException(
                            $"Module '{moduleType.FullName}' declares " +
                            $"dependency '{dependencyType.FullName}' more " +
                            "than once.");
                    }

                    dependencies[dependencyIndex] = dependencyType;
                }

                result.Add(
                    new ResolvedModule(
                        module,
                        moduleType,
                        dependencies));
            }

            return result;
        }

        private static Dictionary<Type, ResolvedModule> CreateModuleMap(
            IReadOnlyList<ResolvedModule> modules)
        {
            Dictionary<Type, ResolvedModule> result =
                new Dictionary<Type, ResolvedModule>(modules.Count);

            for (int index = 0; index < modules.Count; index++)
            {
                result.Add(
                    modules[index].ModuleType,
                    modules[index]);
            }

            return result;
        }

        private static void ValidateDependencies(
            IReadOnlyList<ResolvedModule> modules,
            Dictionary<Type, ResolvedModule> moduleMap)
        {
            for (int moduleIndex = 0;
                 moduleIndex < modules.Count;
                 moduleIndex++)
            {
                ResolvedModule module = modules[moduleIndex];

                for (int dependencyIndex = 0;
                     dependencyIndex < module.Dependencies.Count;
                     dependencyIndex++)
                {
                    Type dependencyType =
                        module.Dependencies[dependencyIndex];

                    if (!moduleMap.ContainsKey(dependencyType))
                    {
                        throw new InvalidOperationException(
                            $"Module '{module.ModuleType.FullName}' depends " +
                            $"on missing module " +
                            $"'{dependencyType.FullName}'.");
                    }
                }
            }
        }

        private static Dictionary<Type, int> CreateInDegrees(
            IReadOnlyList<ResolvedModule> modules)
        {
            Dictionary<Type, int> result =
                new Dictionary<Type, int>(modules.Count);

            for (int index = 0; index < modules.Count; index++)
            {
                result.Add(
                    modules[index].ModuleType,
                    modules[index].Dependencies.Count);
            }

            return result;
        }

        private static Dictionary<Type, List<Type>> CreateDependents(
            IReadOnlyList<ResolvedModule> modules)
        {
            Dictionary<Type, List<Type>> result =
                new Dictionary<Type, List<Type>>(modules.Count);

            for (int index = 0; index < modules.Count; index++)
            {
                result.Add(
                    modules[index].ModuleType,
                    new List<Type>());
            }

            for (int moduleIndex = 0;
                 moduleIndex < modules.Count;
                 moduleIndex++)
            {
                ResolvedModule module = modules[moduleIndex];

                for (int dependencyIndex = 0;
                     dependencyIndex < module.Dependencies.Count;
                     dependencyIndex++)
                {
                    result[module.Dependencies[dependencyIndex]]
                        .Add(module.ModuleType);
                }
            }

            return result;
        }

        private static Queue<ResolvedModule> CreateQueue(
            IReadOnlyList<ResolvedModule> modules,
            Dictionary<Type, int> inDegrees)
        {
            Queue<ResolvedModule> result =
                new Queue<ResolvedModule>();

            for (int index = 0; index < modules.Count; index++)
            {
                ResolvedModule module = modules[index];

                if (inDegrees[module.ModuleType] == 0)
                {
                    result.Enqueue(module);
                }
            }

            return result;
        }

        private static string BuildCircularDependencyMessage(
            IReadOnlyList<ResolvedModule> modules,
            Dictionary<Type, ResolvedModule> moduleMap)
        {
            Dictionary<Type, int> states =
                new Dictionary<Type, int>(modules.Count);
            List<Type> path = new List<Type>();

            for (int index = 0; index < modules.Count; index++)
            {
                Type moduleType = modules[index].ModuleType;

                if (states.TryGetValue(moduleType, out int state) &&
                    state != 0)
                {
                    continue;
                }

                if (TryFindCycle(
                        moduleType,
                        moduleMap,
                        states,
                        path,
                        out string cycle))
                {
                    return $"Circular module dependency detected: " +
                           $"{cycle}.";
                }
            }

            return "Circular module dependency detected.";
        }

        private static bool TryFindCycle(
            Type moduleType,
            Dictionary<Type, ResolvedModule> moduleMap,
            Dictionary<Type, int> states,
            List<Type> path,
            out string cycle)
        {
            states[moduleType] = 1;
            path.Add(moduleType);

            IReadOnlyList<Type> dependencies =
                moduleMap[moduleType].Dependencies;

            for (int index = 0;
                 index < dependencies.Count;
                 index++)
            {
                Type dependencyType = dependencies[index];

                if (!states.TryGetValue(
                        dependencyType,
                        out int dependencyState))
                {
                    dependencyState = 0;
                }

                if (dependencyState == 0)
                {
                    if (TryFindCycle(
                            dependencyType,
                            moduleMap,
                            states,
                            path,
                            out cycle))
                    {
                        return true;
                    }

                    continue;
                }

                if (dependencyState != 1)
                {
                    continue;
                }

                int cycleStart = path.IndexOf(dependencyType);
                List<string> names =
                    new List<string>(
                        path.Count - cycleStart + 1);

                for (int pathIndex = cycleStart;
                     pathIndex < path.Count;
                     pathIndex++)
                {
                    names.Add(path[pathIndex].Name);
                }

                names.Add(dependencyType.Name);
                cycle = string.Join(" -> ", names);
                return true;
            }

            path.RemoveAt(path.Count - 1);
            states[moduleType] = 2;
            cycle = null;
            return false;
        }
    }
}
