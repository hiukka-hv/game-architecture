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
        public const string SfxId = "sfx";

        /// <summary>Short effects play often and need no decode delay: decoded in memory, mono, preloaded.</summary>
        internal static readonly OptimizationModels.AudioClipDefaults SfxClips =
            new OptimizationModels.AudioClipDefaults(true, true, false, 1f);

        /// <summary>Music streams from disk: no preload, loaded off the main thread.</summary>
        internal static readonly OptimizationModels.AudioClipDefaults MusicClips =
            new OptimizationModels.AudioClipDefaults(false, false, true);

        private const string AndroidPlatform = "Android";
        private const string IosPlatform = "iPhone";
        private const int SmallSourceSize = 256;

        public static List<OptimizationModels.OptimizationProfile> Create()
        {
            var profiles = new List<OptimizationModels.OptimizationProfile>
            {
                CreateTextureProfile(BalancedId, "Balanced", 2048, 70, 0.7f),
                CreateTextureProfile(SizeFocusedId, "Size Focused", 1024, 50, 0.5f),
                CreateTextureProfile(VisualQualityId, "Visual Quality", 4096, 85, 0.85f)
            };
            profiles.Add(CreateMusicStreaming());
            profiles.Add(CreateSfx());
            return profiles;
        }

        /// <summary>Default texture overrides for a built-in profile ID; empty for any other ID.</summary>
        public static IReadOnlyList<OptimizationModels.TexturePlatformOverride> CreateOverrides(string profileId)
        {
            switch (profileId)
            {
                case BalancedId:
                case MusicStreamingId:
                case SfxId:
                    return Pair(2048, TextureImporterFormat.ASTC_6x6, 2048, TextureImporterFormat.ASTC_6x6, profileId);
                case SizeFocusedId:
                    return Pair(1024, TextureImporterFormat.ASTC_8x8, 1024, TextureImporterFormat.ASTC_6x6, profileId);
                case VisualQualityId:
                    return Pair(2048, TextureImporterFormat.ASTC_4x4, 2048, TextureImporterFormat.ASTC_4x4, profileId);
                default:
                    return new OptimizationModels.TexturePlatformOverride[0];
            }
        }

        /// <summary>
        /// Default format rules of a built-in profile row. Small textures and normal maps keep 4x4 (Size Focused
        /// lets normal maps go to 6x6, usable since astcenc 4.4); textures with alpha follow Unity's RGBA default
        /// of 4x4 in Balanced and 6x6 in Size Focused. Small means a source of 256 px or less, where larger blocks
        /// save only a few KB but blur visibly.
        /// </summary>
        public static IReadOnlyList<OptimizationModels.TextureFormatRule> CreateRules(string profileId, string platform)
        {
            switch (profileId)
            {
                case BalancedId:
                case MusicStreamingId:
                case SfxId:
                    return new[]
                    {
                        OptimizationModels.TextureFormatRule.Create(TextureImporterFormat.ASTC_4x4, SmallSourceSize),
                        OptimizationModels.TextureFormatRule.Create(TextureImporterFormat.ASTC_4x4,
                            textureType: TextureImporterType.NormalMap),
                        OptimizationModels.TextureFormatRule.Create(TextureImporterFormat.ASTC_4x4,
                            alpha: OptimizationModels.AlphaFilter.WithAlpha)
                    };
                case SizeFocusedId:
                    var rules = new List<OptimizationModels.TextureFormatRule>
                    {
                        OptimizationModels.TextureFormatRule.Create(TextureImporterFormat.ASTC_4x4, SmallSourceSize)
                    };
                    if (platform == AndroidPlatform)
                    {
                        rules.Add(OptimizationModels.TextureFormatRule.Create(TextureImporterFormat.ASTC_6x6,
                            textureType: TextureImporterType.NormalMap));
                        rules.Add(OptimizationModels.TextureFormatRule.Create(TextureImporterFormat.ASTC_6x6,
                            alpha: OptimizationModels.AlphaFilter.WithAlpha));
                    }
                    return rules;
                default:
                    return new OptimizationModels.TextureFormatRule[0];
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
                textureOverrides: CreateOverrides(MusicStreamingId),
                clipFlags: MusicClips);
        }

        private static OptimizationModels.OptimizationProfile CreateSfx()
        {
            return OptimizationModels.OptimizationProfile.Create(
                SfxId,
                "SFX",
                2048,
                70,
                0.5f,
                AudioClipLoadType.DecompressOnLoad,
                textureOverrides: CreateOverrides(SfxId),
                clipFlags: SfxClips);
        }

        /// <summary>Clip flags of a built-in audio profile; null for any other ID.</summary>
        public static OptimizationModels.AudioClipDefaults ClipDefaults(string profileId)
        {
            switch (profileId)
            {
                case MusicStreamingId:
                    return MusicClips;
                case SfxId:
                    return SfxClips;
                default:
                    return null;
            }
        }

        /// <summary>
        /// Folder rules a new config starts with: music streams, ambience stays compressed in memory, effects and UI
        /// sounds use SFX. Each matches its folder anywhere in the project, such as Assets/Game/Audio/Sfx.
        /// </summary>
        public static List<OptimizationModels.OptimizationPathRule> CreatePathRules()
        {
            return new List<OptimizationModels.OptimizationPathRule>
            {
                FolderRule("Audio/Music", MusicStreamingId),
                FolderRule("Audio/Ambience", BalancedId),
                FolderRule("Audio/Sfx", SfxId),
                FolderRule("Audio/UI", SfxId)
            };
        }

        private static OptimizationModels.OptimizationPathRule FolderRule(string folder, string profileId)
        {
            return OptimizationModels.OptimizationPathRule.Create(
                folder, OptimizationModels.AssetKind.Audio, profileId, false, matchAnywhere: true);
        }

        private static OptimizationModels.TexturePlatformOverride[] Pair(
            int androidSize,
            TextureImporterFormat androidFormat,
            int iosSize,
            TextureImporterFormat iosFormat,
            string profileId)
        {
            return new[]
            {
                OptimizationModels.TexturePlatformOverride.Create(AndroidPlatform, androidSize, androidFormat,
                    formatRules: CreateRules(profileId, AndroidPlatform)),
                OptimizationModels.TexturePlatformOverride.Create(IosPlatform, iosSize, iosFormat,
                    formatRules: CreateRules(profileId, IosPlatform))
            };
        }
    }
}
