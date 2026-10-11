using System.Collections.Generic;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Optimization.Editor
{
    internal static class OptimizationDefaultProfiles
    {
        public const string BalancedId = "balanced";
        public const string SizeFocusedId = "size-focused";
        public const string VisualQualityId = "visual-quality";

        public static List<OptimizationModels.OptimizationProfile> Create()
        {
            return new List<OptimizationModels.OptimizationProfile>
            {
                OptimizationModels.OptimizationProfile.Create(
                    BalancedId,
                    "Balanced",
                    2048,
                    70,
                    0.7f,
                    AudioClipLoadType.CompressedInMemory),
                OptimizationModels.OptimizationProfile.Create(
                    SizeFocusedId,
                    "Size Focused",
                    1024,
                    50,
                    0.5f,
                    AudioClipLoadType.CompressedInMemory),
                OptimizationModels.OptimizationProfile.Create(
                    VisualQualityId,
                    "Visual Quality",
                    4096,
                    85,
                    0.85f,
                    AudioClipLoadType.CompressedInMemory)
            };
        }
    }
}
