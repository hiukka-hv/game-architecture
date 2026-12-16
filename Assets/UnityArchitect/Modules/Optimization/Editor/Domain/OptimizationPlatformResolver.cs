using System;
using System.Collections.Generic;
using UnityEditor;

namespace UnityArchitect.Platforms.Unity.Optimization.Editor
{
    internal sealed class OptimizationPlatformResolver
    {
        public OptimizationModels.PlatformDescriptor ResolveActive()
        {
            return Resolve(EditorUserBuildSettings.activeBuildTarget);
        }

        internal OptimizationModels.PlatformDescriptor Resolve(
            BuildTarget target)
        {
            return CreateDescriptor(
                target,
                target == EditorUserBuildSettings.activeBuildTarget);
        }

        public IReadOnlyList<OptimizationModels.PlatformDescriptor>
            ResolveSupported()
        {
            var descriptors =
                new List<OptimizationModels.PlatformDescriptor>();
            var targetValues = new HashSet<int>();
            Array targets = Enum.GetValues(typeof(BuildTarget));

            foreach (BuildTarget target in targets)
            {
                if (!targetValues.Add((int)target))
                {
                    continue;
                }

                BuildTargetGroup group =
                    BuildPipeline.GetBuildTargetGroup(target);
                if (group == BuildTargetGroup.Unknown ||
                    !BuildPipeline.IsBuildTargetSupported(group, target))
                {
                    continue;
                }

                OptimizationModels.PlatformDescriptor descriptor =
                    CreateDescriptor(
                    target,
                    target == EditorUserBuildSettings.activeBuildTarget);
                if (descriptor.IsSupported)
                {
                    descriptors.Add(descriptor);
                }
            }

            return descriptors;
        }

        /// <summary>Distinct texture importer platform names of every known build target group.</summary>
        internal static IReadOnlyList<string> GetKnownImporterPlatformNames()
        {
            var names = new List<string>();
            foreach (BuildTargetGroup group in Enum.GetValues(typeof(BuildTargetGroup)))
            {
                string name = GetImporterPlatformName(group);
                if (!string.IsNullOrEmpty(name) && !names.Contains(name))
                {
                    names.Add(name);
                }
            }

            return names;
        }

        /// <summary>Finds the build target whose group uses the given texture importer platform name.</summary>
        internal static bool TryResolveImporterPlatform(string importerPlatformName, out BuildTarget target)
        {
            target = BuildTarget.NoTarget;
            if (string.IsNullOrWhiteSpace(importerPlatformName))
            {
                return false;
            }

            foreach (BuildTarget candidate in Enum.GetValues(typeof(BuildTarget)))
            {
                BuildTargetGroup group = BuildPipeline.GetBuildTargetGroup(candidate);
                if (group != BuildTargetGroup.Unknown &&
                    string.Equals(GetImporterPlatformName(group), importerPlatformName, StringComparison.Ordinal))
                {
                    target = candidate;
                    return true;
                }
            }

            return false;
        }

        internal static string GetImporterPlatformName(
            BuildTargetGroup group)
        {
            switch (group)
            {
                case BuildTargetGroup.Android:
                    return "Android";
                case BuildTargetGroup.iOS:
                    return "iPhone";
                case BuildTargetGroup.WebGL:
                    return "WebGL";
                case BuildTargetGroup.Standalone:
                    return "Standalone";
                case BuildTargetGroup.WSA:
                    return "Windows Store Apps";
                case BuildTargetGroup.Switch:
                    return "Nintendo Switch";
                case BuildTargetGroup.tvOS:
                    return "tvOS";
                default:
                    return string.Empty;
            }
        }

        private static OptimizationModels.PlatformDescriptor CreateDescriptor(
            BuildTarget target,
            bool isActive)
        {
            BuildTargetGroup group = BuildPipeline.GetBuildTargetGroup(target);
            string importerPlatformName = GetImporterPlatformName(group);
            bool isSupported = group != BuildTargetGroup.Unknown &&
                               !string.IsNullOrEmpty(importerPlatformName) &&
                               BuildPipeline.IsBuildTargetSupported(
                                   group,
                                   target);
            return new OptimizationModels.PlatformDescriptor(
                target.ToString(),
                ObjectNames.NicifyVariableName(target.ToString()),
                target,
                group,
                importerPlatformName,
                isActive,
                isSupported);
        }
    }
}
