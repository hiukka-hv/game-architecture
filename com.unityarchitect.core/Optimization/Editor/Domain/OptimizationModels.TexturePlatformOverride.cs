using System;
using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Optimization.Editor
{
    public static partial class OptimizationModels
    {
        /// <summary>
        /// Texture platform override that a profile writes for one named importer platform
        /// (for example Android or iPhone), independent of the active build target. Serialized config data.
        /// </summary>
        [Serializable]
        public sealed class TexturePlatformOverride
        {
            [SerializeField]
            [TexturePlatformName]
            [Tooltip("Texture importer platform name, such as Android or iPhone.")]
            private string platformName = string.Empty;

            [SerializeField]
            private int maxTextureSize = 2048;

            [SerializeField]
            private TextureImporterFormat format = TextureImporterFormat.ASTC_6x6;

            [SerializeField]
            [Range(0, 100)]
            private int compressionQuality = 50;

            public string PlatformName => platformName;
            public int MaxTextureSize => maxTextureSize;
            public TextureImporterFormat Format => format;
            public int CompressionQuality => compressionQuality;

            internal static TexturePlatformOverride Create(
                string platformName,
                int maxTextureSize,
                TextureImporterFormat format,
                int compressionQuality = 50)
            {
                return new TexturePlatformOverride
                {
                    platformName = platformName,
                    maxTextureSize = maxTextureSize,
                    format = format,
                    compressionQuality = compressionQuality
                };
            }

            internal bool TryValidate(out string error)
            {
                if (!OptimizationPlatformResolver.TryResolveImporterPlatform(platformName, out BuildTarget target))
                {
                    error = $"Texture override platform '{platformName}' is not a known importer platform.";
                    return false;
                }

                if (maxTextureSize <= 0 || !Mathf.IsPowerOfTwo(maxTextureSize))
                {
                    error = $"Texture override for {platformName}: max size must be a positive power of two.";
                    return false;
                }

                if (compressionQuality < 0 || compressionQuality > 100)
                {
                    error = $"Texture override for {platformName}: compression quality must be 0 to 100.";
                    return false;
                }

                if (!Enum.IsDefined(typeof(TextureImporterFormat), format) ||
                    !TextureImporter.IsPlatformTextureFormatValid(TextureImporterType.Default, target, format))
                {
                    error = $"Texture override for {platformName}: format {format} is not valid for {target}.";
                    return false;
                }

                error = string.Empty;
                return true;
            }
        }
    }
}
