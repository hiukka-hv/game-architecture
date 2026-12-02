using System;
using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Optimization.Editor
{
    public static partial class OptimizationModels
    {
        [Serializable]
        public sealed class PlatformDescriptor
        {
            public PlatformDescriptor(
                string id,
                string displayName,
                BuildTarget target,
                BuildTargetGroup group,
                string importerPlatformName,
                bool isActive,
                bool isSupported)
            {
                Id = id;
                DisplayName = displayName;
                Target = target;
                Group = group;
                ImporterPlatformName = importerPlatformName;
                IsActive = isActive;
                IsSupported = isSupported;
            }

            public string Id { get; }
            public string DisplayName { get; }
            public BuildTarget Target { get; }
            public BuildTargetGroup Group { get; }
            public string ImporterPlatformName { get; }
            public bool IsActive { get; }
            public bool IsSupported { get; }
        }
    }
}
