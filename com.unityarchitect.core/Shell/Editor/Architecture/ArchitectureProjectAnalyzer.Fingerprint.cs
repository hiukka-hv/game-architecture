using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;

namespace Game.Editor
{
    internal static partial class ArchitectureProjectAnalyzer
    {
        private static string CalculateFingerprint(
            IReadOnlyList<ArchitectureAssemblyInfo> assemblies,
            IReadOnlyList<ArchitectureModuleInfo> modules,
            IReadOnlyList<ArchitectureTypeInfo> typeIndex,
            IReadOnlyList<ArchitectureSceneCatalogInfo> sceneCatalogs,
            IReadOnlyList<ArchitectureGameFlowPipelineInfo> gameFlowPipelines,
            IReadOnlyList<ArchitectureValidationResult> validation)
        {
            StringBuilder builder = new StringBuilder(4096);
            AppendAssemblies(builder, assemblies);
            AppendModules(builder, modules);
            AppendValidation(builder, validation);
            for (int index = 0; index < sceneCatalogs.Count; index++)
            {
                sceneCatalogs[index].AppendFingerprint(builder);
            }
            for (int index = 0; index < typeIndex.Count; index++)
            {
                typeIndex[index].AppendFingerprint(builder);
            }
            for (int index = 0; index < gameFlowPipelines.Count; index++)
            {
                gameFlowPipelines[index].AppendFingerprint(builder);
            }

            using (SHA256 sha256 = SHA256.Create())
            {
                byte[] hash = sha256.ComputeHash(Encoding.UTF8.GetBytes(builder.ToString()));
                return BitConverter.ToString(hash).Replace("-", string.Empty).ToLowerInvariant();
            }
        }

        private static void AppendAssemblies(StringBuilder builder, IReadOnlyList<ArchitectureAssemblyInfo> assemblies)
        {
            for (int index = 0; index < assemblies.Count; index++)
            {
                ArchitectureAssemblyInfo assembly = assemblies[index];
                builder.Append(assembly.Name);
                builder.Append('|');
                builder.Append(assembly.EditorOnly);
                builder.Append('|');
                builder.Append(assembly.SourceCount);
                for (int referenceIndex = 0; referenceIndex < assembly.References.Count; referenceIndex++)
                {
                    builder.Append('|');
                    builder.Append(assembly.References[referenceIndex]);
                }
                builder.AppendLine();
            }
        }

        private static void AppendModules(StringBuilder builder, IReadOnlyList<ArchitectureModuleInfo> modules)
        {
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
                for (int dependencyIndex = 0; dependencyIndex < module.Dependencies.Count; dependencyIndex++)
                {
                    builder.Append('|');
                    builder.Append(module.Dependencies[dependencyIndex]);
                }
                builder.AppendLine();
            }
        }

        private static void AppendValidation(
            StringBuilder builder, IReadOnlyList<ArchitectureValidationResult> validation)
        {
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
        }
    }
}
