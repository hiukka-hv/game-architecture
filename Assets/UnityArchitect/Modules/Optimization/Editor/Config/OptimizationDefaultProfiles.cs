using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Optimization.Editor
{
    /// <summary>
    /// Built-in starting profiles. Texture overrides follow Unity's mobile guidance: ASTC on Android and
    /// Apple A8+ devices, 6x6 as the general starting block size, 4x4 for quality-critical textures and
    /// larger blocks where size matters more. Projects tune these values in their own config.
    /// </summary>
    internal static class OptimizationDefaultProfiles
    {
        public const string BalancedId = "balanced";
        public const string SizeFocusedId = "size-focused";
        public const string VisualQualityId = "visual-quality";
        public const string MusicStreamingId = "music-streaming";

        private const string AndroidPlatform = "Android";
        private const string IosPlatform = "iPhone";

        public static List<OptimizationModels.OptimizationProfile> Create()
        {
            var profiles = new List<OptimizationModels.OptimizationProfile>
            {
                CreateTextureProfile(BalancedId, "Balanced", 2048, 70, 0.7f),
                CreateTextureProfile(SizeFocusedId, "Size Focused", 1024, 50, 0.5f),
                CreateTextureProfile(VisualQualityId, "Visual Quality", 4096, 85, 0.85f)
            };
            profiles.Add(CreateMusicStreaming());
            return profiles;
        }

        /// <summary>Default texture overrides for a built-in profile ID; empty for any other ID.</summary>
        public static IReadOnlyList<OptimizationModels.TexturePlatformOverride> CreateOverrides(string profileId)
        {
            switch (profileId)
            {
                case BalancedId:
                    return Pair(2048, TextureImporterFormat.ASTC_6x6, 2048, TextureImporterFormat.ASTC_6x6);
                case SizeFocusedId:
                    return Pair(1024, TextureImporterFormat.ASTC_8x8, 1024, TextureImporterFormat.ASTC_6x6);
                case VisualQualityId:
                    return Pair(2048, TextureImporterFormat.ASTC_4x4, 2048, TextureImporterFormat.ASTC_4x4);
                default:
                    return new OptimizationModels.TexturePlatformOverride[0];
            }
        }

        private static OptimizationModels.OptimizationProfile CreateTextureProfile(
            string id,
            string displayName,
            int maxTextureSize,
            int textureCompressionQuality,
            float audioQuality)
        {
            return OptimizationModels.OptimizationProfile.Create(
                id,
                displayName,
                maxTextureSize,
                textureCompressionQuality,
                audioQuality,
                AudioClipLoadType.CompressedInMemory,
                textureOverrides: CreateOverrides(id));
        }

        private static OptimizationModels.OptimizationProfile CreateMusicStreaming()
        {
            return OptimizationModels.OptimizationProfile.Create(
                MusicStreamingId,
                "Music Streaming",
                2048,
                70,
                0.5f,
                AudioClipLoadType.Streaming,
                textureOverrides: CreateOverrides(BalancedId));
        }

        private static OptimizationModels.TexturePlatformOverride[] Pair(
            int androidSize,
            TextureImporterFormat androidFormat,
            int iosSize,
            TextureImporterFormat iosFormat)
        {
            return new[]
            {
                OptimizationModels.TexturePlatformOverride.Create(AndroidPlatform, androidSize, androidFormat),
                OptimizationModels.TexturePlatformOverride.Create(IosPlatform, iosSize, iosFormat)
            };
        }
    }
}
