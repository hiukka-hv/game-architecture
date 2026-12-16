using System;
using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Optimization.Editor
{
    public static partial class OptimizationModels
    {
        public enum AlphaFilter
        {
            Any,
            WithAlpha,
            WithoutAlpha
        }

        /// <summary>Source facts of a texture that format rules match against, read before import.</summary>
        internal readonly struct TextureFacts
        {
            public TextureFacts(int sourceMaxDimension, bool hasAlpha, TextureImporterType textureType,
                bool isSourceKnown = true)
            {
                SourceMaxDimension = sourceMaxDimension;
                HasAlpha = hasAlpha;
                TextureType = textureType;
                IsSourceKnown = isSourceKnown;
            }

            public int SourceMaxDimension { get; }
            public bool HasAlpha { get; }
            public TextureImporterType TextureType { get; }

            /// <summary>False when Unity could not report source size and alpha; alpha is then assumed.</summary>
            public bool IsSourceKnown { get; }

            /// <summary>
            /// Reads source size and alpha. Unity throws ArgumentException when the importer holds no source
            /// information (seen after a preview import); the facts then assume alpha and an unknown size, so rules
            /// lean to the sharper format and size rules do not match. Analyze reports the assumption.
            /// </summary>
            public static TextureFacts From(TextureImporter importer)
            {
                try
                {
                    importer.GetSourceTextureWidthAndHeight(out int width, out int height);
                    return new TextureFacts(Math.Max(width, height), importer.DoesSourceTextureHaveAlpha(),
                        importer.textureType);
                }
                catch (ArgumentException)
                {
                    return new TextureFacts(0, true, importer.textureType, false);
                }
            }
        }

        /// <summary>
        /// One condition row of a platform override: when a texture matches every set condition, it gets this
        /// format (and max size when set). Rows are read top to bottom; the first match wins. Serialized config data.
        /// </summary>
        [Serializable]
        public sealed class TextureFormatRule
        {
            [SerializeField]
            [Tooltip("Match only this texture type.")]
            private bool matchTextureType;

            [SerializeField]
            private TextureImporterType textureType = TextureImporterType.Default;

            [SerializeField]
            private AlphaFilter alpha = AlphaFilter.Any;

            [SerializeField]
            [Tooltip("Largest source width or height in pixels to match. 0 matches any size.")]
            private int maxSourceSize;

            [SerializeField]
            private TextureImporterFormat format = TextureImporterFormat.ASTC_4x4;

            [SerializeField]
            [Tooltip("Max Size for matching textures. 0 keeps the platform row's Max Size.")]
            private int maxTextureSize;

            public bool MatchTextureType => matchTextureType;
            public TextureImporterType TextureType => textureType;
            public AlphaFilter Alpha => alpha;
            public int MaxSourceSize => maxSourceSize;
            public TextureImporterFormat Format => format;
            public int MaxTextureSize => maxTextureSize;

            internal static TextureFormatRule Create(
                TextureImporterFormat format,
                int maxSourceSize = 0,
                AlphaFilter alpha = AlphaFilter.Any,
                TextureImporterType? textureType = null)
            {
                return new TextureFormatRule
                {
                    format = format,
                    maxSourceSize = maxSourceSize,
                    alpha = alpha,
                    matchTextureType = textureType.HasValue,
                    textureType = textureType ?? TextureImporterType.Default
                };
            }

            internal bool Matches(TextureFacts facts)
            {
                return (!matchTextureType || facts.TextureType == textureType) &&
                       (alpha == AlphaFilter.Any || (alpha == AlphaFilter.WithAlpha) == facts.HasAlpha) &&
                       (maxSourceSize <= 0 || (facts.SourceMaxDimension > 0 &&
                                               facts.SourceMaxDimension <= maxSourceSize));
            }

            internal string Describe()
            {
                string type = matchTextureType ? textureType.ToString() : "any type";
                string size = maxSourceSize > 0 ? $"≤ {maxSourceSize} px" : "any size";
                return $"{type}, {alpha}, {size} → {format}";
            }

            internal bool TryValidate(BuildTarget target, out string error)
            {
                if (maxSourceSize < 0)
                {
                    error = "Format rule source size cannot be negative.";
                    return false;
                }

                if (maxTextureSize < 0 || (maxTextureSize > 0 && !Mathf.IsPowerOfTwo(maxTextureSize)))
                {
                    error = "Format rule max size must be 0 or a power of two.";
                    return false;
                }

                if (!Enum.IsDefined(typeof(TextureImporterFormat), format) ||
                    !TextureImporter.IsPlatformTextureFormatValid(TextureImporterType.Default, target, format))
                {
                    error = $"Format rule format {format} is not valid for {target}.";
                    return false;
                }

                error = string.Empty;
                return true;
            }
        }
    }
}
