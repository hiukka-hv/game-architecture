using System;
using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Optimization.Editor
{
    public static partial class OptimizationModels
    {
        [Serializable]
        public sealed class OptimizationChange
        {
            public OptimizationChange(
                string assetPath,
                ChangeKind kind,
                ChangeSafety safety,
                OptimizationProfile profile,
                string reason)
            {
                AssetPath = assetPath;
                Kind = kind;
                Safety = safety;
                Profile = profile;
                Reason = reason;
            }

            public string AssetPath { get; }
            public ChangeKind Kind { get; }
            public ChangeSafety Safety { get; }
            public OptimizationProfile Profile { get; }
            public string Reason { get; }
        }
    }
}
