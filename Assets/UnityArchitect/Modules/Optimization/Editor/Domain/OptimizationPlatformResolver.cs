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

        internal static string GetImporterPlatformName(
            BuildTargetGroup group)
        {
            switch (group.ToString())
            {
                case "Android":
                    return "Android";
                case "iOS":
                    return "iPhone";
                case "WebGL":
                    return "WebGL";
                case "Standalone":
                    return "Standalone";
                case "WSA":
                    return "Windows Store Apps";
                case "Switch":
                    return "Nintendo Switch";
                case "tvOS":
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
