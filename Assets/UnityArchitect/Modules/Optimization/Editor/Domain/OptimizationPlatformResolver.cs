using System;
using System.Collections.Generic;
using UnityEditor;

namespace UnityArchitect.Platforms.Unity.Optimization.Editor
{
    internal sealed class OptimizationPlatformResolver
    {
        public OptimizationModels.PlatformDescriptor ResolveActive()
        {
            BuildTarget target = EditorUserBuildSettings.activeBuildTarget;
            return CreateDescriptor(target, true);
        }

        public IReadOnlyList<OptimizationModels.PlatformDescriptor>
            ResolveSupported()
        {
            var descriptors =
                new List<OptimizationModels.PlatformDescriptor>();
            Array targets = Enum.GetValues(typeof(BuildTarget));

            foreach (BuildTarget target in targets)
            {
                BuildTargetGroup group =
                    BuildPipeline.GetBuildTargetGroup(target);
                if (group == BuildTargetGroup.Unknown ||
                    !BuildPipeline.IsBuildTargetSupported(group, target))
                {
                    continue;
                }

                descriptors.Add(CreateDescriptor(
                    target,
                    target == EditorUserBuildSettings.activeBuildTarget));
            }

            return descriptors;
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
                default:
                    return group.ToString();
            }
        }

        private static OptimizationModels.PlatformDescriptor CreateDescriptor(
            BuildTarget target,
            bool isActive)
        {
            BuildTargetGroup group = BuildPipeline.GetBuildTargetGroup(target);
            string id = group == BuildTargetGroup.Unknown
                ? target.ToString()
                : group.ToString();
            return new OptimizationModels.PlatformDescriptor(
                id,
                ObjectNames.NicifyVariableName(target.ToString()),
                target,
                group,
                GetImporterPlatformName(group),
                isActive,
                BuildPipeline.IsBuildTargetSupported(group, target));
        }
    }
}
