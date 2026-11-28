using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEditor.Compilation;
using UnityEngine;
using UnityArchitect.Core.Modules;

namespace Game.Editor
{
    [Serializable]
    internal sealed class ArchitectureAssemblyInfo
    {
        [SerializeField]
        private string name;

        [SerializeField]
        private bool editorOnly;

        [SerializeField]
        private int sourceCount;

        [SerializeField]
        private string[] references;

        public string Name => name;
        public bool EditorOnly => editorOnly;
        public int SourceCount => sourceCount;
        public IReadOnlyList<string> References => references;

        public ArchitectureAssemblyInfo(
            string name,
            bool editorOnly,
            int sourceCount,
            string[] references)
        {
            this.name = name;
            this.editorOnly = editorOnly;
            this.sourceCount = sourceCount;
            this.references = references ?? Array.Empty<string>();
        }
    }

    [Serializable]
    internal sealed class ArchitectureModuleInfo
    {
        [SerializeField]
        private string typeName;

        [SerializeField]
        private string displayName;

        [SerializeField]
        private string layer;

        [SerializeField]
        private string assembly;

        [SerializeField]
        private string dependencyStatus;

        [SerializeField]
        private string[] dependencies;

        public string TypeName => typeName;
        public string DisplayName => displayName;
        public string Layer => layer;
        public string Assembly => assembly;
        public string DependencyStatus => dependencyStatus;
        public IReadOnlyList<string> Dependencies => dependencies;

        public ArchitectureModuleInfo(
            string typeName,
            string displayName,
            string layer,
            string assembly,
            string dependencyStatus,
            string[] dependencies)
        {
            this.typeName = typeName;
            this.displayName = displayName;
            this.layer = layer;
            this.assembly = assembly;
            this.dependencyStatus = dependencyStatus;
            this.dependencies = dependencies ?? Array.Empty<string>();
        }
    }

    [Serializable]
    internal sealed class ArchitectureValidationResult
    {
        [SerializeField]
        private bool success;

        [SerializeField]
        private string title;

        [SerializeField]
        private string message;

        [SerializeField]
        private string assetPath;

        public bool Success => success;
        public string Title => title;
        public string Message => message;
        public string AssetPath => assetPath;

        public ArchitectureValidationResult(
            bool success,
            string title,
            string message,
            string assetPath)
        {
            this.success = success;
            this.title = title;
            this.message = message;
            this.assetPath = assetPath;
        }
    }

    [Serializable]
    internal sealed class ArchitectureManifest
    {
        public const int CurrentSchemaVersion = 4;

        [SerializeField]
        private int schemaVersion;

        [SerializeField]
        private string generatedAtUtc;

        [SerializeField]
        private string unityVersion;

        [SerializeField]
        private string activeBuildTarget;

        [SerializeField]
        private string projectFingerprint;

        [SerializeField]
        private ArchitectureAssemblyInfo[] assemblies;

        [SerializeField]
        private ArchitectureModuleInfo[] modules;

        [SerializeField]
        private ArchitectureTypeInfo[] typeIndex;

        [SerializeField]
        private ArchitectureSceneCatalogInfo[] sceneCatalogs;

        [SerializeField]
        private ArchitectureGameFlowPipelineInfo[] gameFlowPipelines;

        [SerializeField]
        private ArchitectureValidationResult[] validation;

        public int SchemaVersion => schemaVersion;
        public string ProjectFingerprint => projectFingerprint;

        public ArchitectureManifest(
            ArchitectureAssemblyInfo[] assemblies,
            ArchitectureModuleInfo[] modules,
            ArchitectureTypeInfo[] typeIndex,
            ArchitectureSceneCatalogInfo[] sceneCatalogs,
            ArchitectureGameFlowPipelineInfo[] gameFlowPipelines,
            ArchitectureValidationResult[] validation,
            string projectFingerprint)
        {
            schemaVersion = CurrentSchemaVersion;
            generatedAtUtc = DateTime.UtcNow.ToString("O");
            unityVersion = Application.unityVersion;
            activeBuildTarget =
                EditorUserBuildSettings.activeBuildTarget.ToString();
            this.projectFingerprint = projectFingerprint;
            this.assemblies = assemblies ?? Array.Empty<ArchitectureAssemblyInfo>();
            this.modules = modules ?? Array.Empty<ArchitectureModuleInfo>();
            this.typeIndex =
                typeIndex ?? Array.Empty<ArchitectureTypeInfo>();
            this.sceneCatalogs =
                sceneCatalogs ?? Array.Empty<ArchitectureSceneCatalogInfo>();
            this.gameFlowPipelines =
                gameFlowPipelines ??
                Array.Empty<ArchitectureGameFlowPipelineInfo>();
            this.validation =
                validation ?? Array.Empty<ArchitectureValidationResult>();
        }
    }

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

        private static string CalculateFingerprint(
            IReadOnlyList<ArchitectureAssemblyInfo> assemblies,
            IReadOnlyList<ArchitectureModuleInfo> modules,
            IReadOnlyList<ArchitectureTypeInfo> typeIndex,
            IReadOnlyList<ArchitectureSceneCatalogInfo> sceneCatalogs,
            IReadOnlyList<ArchitectureGameFlowPipelineInfo>
                gameFlowPipelines,
            IReadOnlyList<ArchitectureValidationResult> validation)
        {
            StringBuilder builder = new StringBuilder(4096);

            for (int index = 0; index < assemblies.Count; index++)
            {
                ArchitectureAssemblyInfo assembly = assemblies[index];
                builder.Append(assembly.Name);
                builder.Append('|');
                builder.Append(assembly.EditorOnly);
                builder.Append('|');
                builder.Append(assembly.SourceCount);

                for (int referenceIndex = 0;
                     referenceIndex < assembly.References.Count;
                     referenceIndex++)
                {
                    builder.Append('|');
                    builder.Append(assembly.References[referenceIndex]);
                }

                builder.AppendLine();
            }

            for (int index = 0; index < modules.Count; index++)
            {
                ArchitectureModuleInfo module = modules[index];
                builder.Append(module.TypeName);
                builder.Append('|');
                builder.Append(module.Layer);
                builder.Append('|');
                builder.Append(module.Assembly);
                builder.Append('|');
                builder.Append(module.DependencyStatus);

                for (int dependencyIndex = 0;
                     dependencyIndex < module.Dependencies.Count;
                     dependencyIndex++)
                {
                    builder.Append('|');
                    builder.Append(module.Dependencies[dependencyIndex]);
                }

                builder.AppendLine();
            }

            for (int index = 0; index < validation.Count; index++)
            {
                ArchitectureValidationResult result = validation[index];
                builder.Append(result.Success);
                builder.Append('|');
                builder.Append(result.Title);
                builder.Append('|');
                builder.Append(result.Message);
                builder.Append('|');
                builder.Append(result.AssetPath);
                builder.AppendLine();
            }

            for (int index = 0; index < sceneCatalogs.Count; index++)
            {
                sceneCatalogs[index].AppendFingerprint(builder);
            }

            for (int index = 0; index < typeIndex.Count; index++)
            {
                typeIndex[index].AppendFingerprint(builder);
            }

            for (int index = 0;
                 index < gameFlowPipelines.Count;
                 index++)
            {
                gameFlowPipelines[index].AppendFingerprint(builder);
            }

            using (SHA256 sha256 = SHA256.Create())
            {
                byte[] bytes =
                    Encoding.UTF8.GetBytes(builder.ToString());
                byte[] hash = sha256.ComputeHash(bytes);

                return BitConverter
                    .ToString(hash)
                    .Replace("-", string.Empty)
                    .ToLowerInvariant();
            }
        }

    }
}
