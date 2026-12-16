using System;
using System.Collections.Generic;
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

            [SerializeField]
            [Tooltip("Read top to bottom; the first rule a texture matches sets its format. Others use Format.")]
            private List<TextureFormatRule> formatRules = new List<TextureFormatRule>();

            public string PlatformName => platformName;
            public int MaxTextureSize => maxTextureSize;
            public TextureImporterFormat Format => format;
            public int CompressionQuality => compressionQuality;
            public IReadOnlyList<TextureFormatRule> FormatRules =>
                formatRules ?? (IReadOnlyList<TextureFormatRule>)Array.Empty<TextureFormatRule>();

            /// <summary>Resolves the format and max size for a texture: the first matching rule, else this row.</summary>
            internal TextureFormatRule Resolve(TextureFacts facts, out TextureImporterFormat resolvedFormat,
                out int resolvedMaxSize)
            {
                foreach (TextureFormatRule rule in FormatRules)
                {
                    if (rule != null && rule.Matches(facts))
                    {
                        resolvedFormat = rule.Format;
                        resolvedMaxSize = rule.MaxTextureSize > 0 ? rule.MaxTextureSize : maxTextureSize;
                        return rule;
                    }
                }

                resolvedFormat = format;
                resolvedMaxSize = maxTextureSize;
                return null;
            }

            /// <summary>Adds rules when the row has none, so upgrades never replace a project's own rules.</summary>
            internal bool TryAddDefaultRules(IEnumerable<TextureFormatRule> rules)
            {
                if (formatRules != null && formatRules.Count > 0)
                {
                    return false;
                }

                formatRules = new List<TextureFormatRule>(rules);
                return formatRules.Count > 0;
            }

            internal static TexturePlatformOverride Create(
                string platformName,
                int maxTextureSize,
                TextureImporterFormat format,
                int compressionQuality = 50,
                IEnumerable<TextureFormatRule> formatRules = null)
            {
                return new TexturePlatformOverride
                {
                    formatRules = formatRules == null
                        ? new List<TextureFormatRule>()
                        : new List<TextureFormatRule>(formatRules),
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

                foreach (TextureFormatRule rule in FormatRules)
                {
                    if (rule == null)
                    {
                        error = $"Texture override for {platformName}: a format rule is missing.";
                        return false;
                    }

                    if (!rule.TryValidate(target, out string ruleError))
                    {
                        error = $"Texture override for {platformName}: {ruleError}";
                        return false;
                    }
                }

                error = string.Empty;
                return true;
            }
        }
    }
}
