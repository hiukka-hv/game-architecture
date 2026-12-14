using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Compilation;
using UnityArchitect.Core.Modules;

namespace Game.Editor
{
    internal static partial class ArchitectureProjectAnalyzer
    {
        private const string TestFrameworkAssemblyName = "nunit.framework";

        private static ArchitectureAssemblyInfo[] cachedAssemblies;
        private static ArchitectureModuleInfo[] cachedModules;

        public static ArchitectureManifest Analyze()
        {
            ArchitectureAssemblyInfo[] assemblies = CollectAssemblies();
            ArchitectureModuleInfo[] modules = CollectModules();
            ArchitectureTypeInfo[] typeIndex =
                ArchitectureTypeIndexCollector.Collect();
            ArchitectureSceneCatalogInfo[] sceneCatalogs =
                ArchitectureSceneFlowCollector.CollectSceneCatalogs();
            ArchitectureGameFlowPipelineInfo[] gameFlowPipelines =
                ArchitectureSceneFlowCollector
                    .CollectGameFlowPipelines();
            ArchitectureValidationResult[] validation = ValidateProject();

            return new ArchitectureManifest(
                assemblies,
                modules,
                typeIndex,
                sceneCatalogs,
                gameFlowPipelines,
                validation,
                CalculateFingerprint(
                    assemblies,
                    modules,
                    typeIndex,
                    sceneCatalogs,
                    gameFlowPipelines,
                    validation));
        }

        public static ArchitectureAssemblyInfo[] CollectAssemblies()
        {
            if (cachedAssemblies != null)
            {
                return cachedAssemblies;
            }

            Assembly[] compiledAssemblies =
                CompilationPipeline.GetAssemblies();
            List<ArchitectureAssemblyInfo> result =
                new List<ArchitectureAssemblyInfo>();

            for (int index = 0;
                 index < compiledAssemblies.Length;
                 index++)
            {
                Assembly assembly = compiledAssemblies[index];
                if (!assembly.name.StartsWith(
                        "UnityArchitect.",
                        StringComparison.Ordinal))
                {
                    continue;
                }

                string[] references =
                    new string[assembly.assemblyReferences.Length];

                for (int referenceIndex = 0;
                     referenceIndex < references.Length;
                     referenceIndex++)
                {
                    references[referenceIndex] =
                        assembly.assemblyReferences[referenceIndex].name;
                }

                Array.Sort(references, StringComparer.Ordinal);

                result.Add(
                    new ArchitectureAssemblyInfo(
                        assembly.name,
                        (assembly.flags & AssemblyFlags.EditorAssembly) != 0,
                        assembly.sourceFiles.Length,
                        references));
            }

            result.Sort(
                (left, right) => string.Compare(
                    left.Name,
                    right.Name,
                    StringComparison.Ordinal));

            cachedAssemblies = result.ToArray();
            return cachedAssemblies;
        }

        public static ArchitectureModuleInfo[] CollectModules()
        {
            if (cachedModules != null)
            {
                return cachedModules;
            }

            List<Type> moduleTypes =
                new List<Type>(TypeCache.GetTypesDerivedFrom<IModule>());
            List<ArchitectureModuleInfo> result =
                new List<ArchitectureModuleInfo>();

            moduleTypes.Sort(
                (left, right) => string.Compare(
                    left.FullName,
                    right.FullName,
                    StringComparison.Ordinal));

            for (int index = 0; index < moduleTypes.Count; index++)
            {
                Type moduleType = moduleTypes[index];
                if (moduleType.IsAbstract ||
                    moduleType.IsInterface ||
                    IsTestAssemblyType(moduleType))
                {
                    continue;
                }

                CollectModuleDependencies(
                    moduleType,
                    out string dependencyStatus,
                    out string[] dependencies);

                result.Add(
                    new ArchitectureModuleInfo(
                        moduleType.FullName,
                        moduleType.Name,
                        GetModuleLayer(moduleType),
                        moduleType.Assembly.GetName().Name,
                        dependencyStatus,
                        dependencies));
            }

            cachedModules = result.ToArray();
            return cachedModules;
        }

        public static ArchitectureValidationResult[] ValidateProject()
        {
            List<ArchitectureValidationResult> results =
                new List<ArchitectureValidationResult>();

            ValidateAllAssetsWithMethod(results, "Validate");
            ValidateSceneCatalogEntries(results);
            ValidateSettingsComposition(results);
            ValidateAudioAddressables(results);
            ValidateBuildScenes(results);
            ValidateAssemblyDefinitions(results);
            ValidateDependencyBoundaries(results);
            ValidateCoreModules(results);
            ValidatePersistentServiceLayout(results);

            int failures = 0;
            for (int index = 0; index < results.Count; index++)
            {
                if (!results[index].Success)
                {
                    failures++;
                }
            }

            results.Insert(
                0,
                new ArchitectureValidationResult(
                    failures == 0,
                    "Summary",
                    failures == 0
                        ? $"Validation passed ({results.Count} checks)."
                        : $"Validation found {failures} issue(s).",
                    null));

            return results.ToArray();
        }

        public static string GetModuleLayer(Type moduleType)
        {
            string namespaceName = moduleType.Namespace ?? string.Empty;

            if (namespaceName.StartsWith(
                    "UnityArchitect.Platforms.Unity",
                    StringComparison.Ordinal))
            {
                return "Unity Adapter";
            }

            if (namespaceName.StartsWith(
                    "UnityArchitect.Systems",
                    StringComparison.Ordinal))
            {
                return "Engine Independent";
            }

            if (namespaceName.StartsWith(
                    "UnityArchitect.GameFlow",
                    StringComparison.Ordinal))
            {
                return "Game Flow";
            }

            return "Project";
        }

        // Test assemblies define deliberately invalid modules to exercise Core validation.
        // They are not part of the application's composition, so they must not reach the
        // manifest's module list or dependency validation.
        private static bool IsTestAssemblyType(
            Type type)
        {
            System.Reflection.AssemblyName[] references =
                type.Assembly.GetReferencedAssemblies();

            for (int index = 0; index < references.Length; index++)
            {
                if (string.Equals(
                        references[index].Name,
                        TestFrameworkAssemblyName,
                        StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        private static void CollectModuleDependencies(
            Type moduleType,
            out string status,
            out string[] dependencies)
        {
            if (typeof(UnityEngine.Object).IsAssignableFrom(moduleType))
            {
                status = "Requires scene instance";
                dependencies = Array.Empty<string>();
                return;
            }

            if (moduleType.GetConstructor(Type.EmptyTypes) == null)
            {
                status = "Requires runtime composition";
                dependencies = Array.Empty<string>();
                return;
            }

            try
            {
                IModule module =
                    Activator.CreateInstance(moduleType) as IModule;
                IReadOnlyList<Type> source = module?.Dependencies;

                if (source == null)
                {
                    status = "Unavailable";
                    dependencies = Array.Empty<string>();
                    return;
                }

                dependencies = new string[source.Count];
                for (int index = 0; index < source.Count; index++)
                {
                    dependencies[index] =
                        source[index]?.FullName ?? "<null>";
                }

                Array.Sort(dependencies, StringComparer.Ordinal);
                status = "Captured";
            }
            catch (Exception exception)
            {
                status = "Unavailable: " + exception.GetType().Name;
                dependencies = Array.Empty<string>();
            }
        }
    }
}
