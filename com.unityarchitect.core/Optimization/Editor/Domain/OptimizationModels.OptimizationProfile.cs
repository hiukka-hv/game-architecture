using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Optimization.Editor
{
    public static partial class OptimizationModels
    {
        [Serializable]
        public sealed class OptimizationProfile
        {
            [SerializeField]
            [Tooltip("Checked fields use the configured value. Unchecked fields keep existing importer settings.")]
            private ManagedImportFields managedFields = ManagedImportFields.LegacyDefaults;

            [SerializeField]
            private bool textureReadable;

            [SerializeField]
            private string id = "balanced";

            [SerializeField]
            private string displayName = "Balanced";

            [SerializeField]
            private int maxTextureSize = 2048;

            [SerializeField]
            [Range(0, 100)]
            private int textureCompressionQuality = 70;

            [SerializeField]
            private TextureImporterCompression textureCompression =
                TextureImporterCompression.Compressed;

            [SerializeField]
            [HideInInspector]
            private TextureImporterFormat textureFormat =
                TextureImporterFormat.Automatic;

            [SerializeField]
            private AudioCompressionFormat audioCompressionFormat =
                AudioCompressionFormat.Vorbis;

            [SerializeField]
            [Range(0f, 1f)]
            private float audioQuality = 0.7f;

            [SerializeField]
            private AudioSampleRateSetting audioSampleRateSetting =
                AudioSampleRateSetting.OptimizeSampleRate;

            [SerializeField]
            private int audioSampleRateOverride = 44100;

            [SerializeField]
            private AudioClipLoadType audioLoadType =
                AudioClipLoadType.CompressedInMemory;

            [SerializeField]
            [HideInInspector]
            private float streamingThresholdSeconds = 10f;

            [SerializeField]
            [Tooltip("Force To Mono, when Audio Force To Mono is managed: on for effects, off keeps stereo music.")]
            private bool audioForceToMono;

            [SerializeField]
            [Tooltip("Preload Audio Data, when Audio Preload is managed: on for effects played at once, off for " +
                "streamed music.")]
            private bool audioPreload = true;

            [SerializeField]
            [Tooltip("Load In Background, when Audio Load In Background is managed: on lets long clips load " +
                "without blocking.")]
            private bool audioLoadInBackground;

            [SerializeField]
            [Tooltip("Analyze flags a clip of this profile longer than this many seconds as too long for Decompress " +
                "On Load; 0 turns the check off.")]
            private float decompressMaxSeconds;

            [SerializeField]
            [Tooltip("Per-platform texture overrides written when Texture Platform Overrides is managed.")]
            private List<TexturePlatformOverride> textureOverrides = new List<TexturePlatformOverride>();

            public ManagedImportFields ManagedFields => managedFields;
            public bool TextureReadable => textureReadable;

            internal bool Manages(ManagedImportFields field) => (managedFields & field) != 0;

            public string Id => id;
            public string DisplayName => displayName;
            public int MaxTextureSize => maxTextureSize;
            public int TextureCompressionQuality =>
                textureCompressionQuality;
            public TextureImporterCompression TextureCompression =>
                textureCompression;
            public TextureImporterFormat TextureFormat => textureFormat;
            public AudioCompressionFormat AudioCompressionFormat =>
                audioCompressionFormat;
            public float AudioQuality => audioQuality;
            public AudioSampleRateSetting AudioSampleRateSetting =>
                audioSampleRateSetting;
            public int AudioSampleRateOverride => audioSampleRateOverride;
            public AudioClipLoadType AudioLoadType => audioLoadType;
            public float StreamingThresholdSeconds =>
                streamingThresholdSeconds;
            public bool AudioForceToMono => audioForceToMono;
            public bool AudioPreload => audioPreload;
            public bool AudioLoadInBackground => audioLoadInBackground;
            public float DecompressMaxSeconds => decompressMaxSeconds;
            public IReadOnlyList<TexturePlatformOverride> TextureOverrides =>
                textureOverrides ?? (IReadOnlyList<TexturePlatformOverride>)Array.Empty<TexturePlatformOverride>();

            internal bool TryValidate(out string error)
            {
                error = string.Empty;
                if ((managedFields & ~ManagedImportFields.All) != 0)
                {
                    error = "Profile contains unsupported managed import fields.";
                    return false;
                }
                if (string.IsNullOrWhiteSpace(id))
                {
                    error = "Profile ID is required.";
                    return false;
                }

                if (Manages(ManagedImportFields.TextureMaxSize) &&
                    (maxTextureSize <= 0 || !Mathf.IsPowerOfTwo(maxTextureSize)))
                {
                    error = "Texture max size must be a positive power of two.";
                    return false;
                }

                if (Manages(ManagedImportFields.TextureCompressionQuality) &&
                    (textureCompressionQuality < 0 || textureCompressionQuality > 100))
                {
                    error = "Texture compression quality must be 0 to 100.";
                    return false;
                }

                if ((Manages(ManagedImportFields.TextureCompression) &&
                     !Enum.IsDefined(typeof(TextureImporterCompression), textureCompression)) ||
                    (Manages(ManagedImportFields.AudioCompressionFormat) &&
                     !Enum.IsDefined(typeof(AudioCompressionFormat), audioCompressionFormat)) ||
                    (Manages(ManagedImportFields.AudioSampleRate) &&
                     !Enum.IsDefined(typeof(AudioSampleRateSetting), audioSampleRateSetting)) ||
                    (Manages(ManagedImportFields.AudioLoadType) &&
                     !Enum.IsDefined(typeof(AudioClipLoadType), audioLoadType)))
                {
                    error = "A managed field contains an unsupported importer enum.";
                    return false;
                }

                if (Manages(ManagedImportFields.AudioQuality) &&
                    (float.IsNaN(audioQuality) || float.IsInfinity(audioQuality) ||
                     audioQuality < 0f || audioQuality > 1f))
                {
                    error = "Audio quality must be between zero and one.";
                    return false;
                }

                if (Manages(ManagedImportFields.AudioSampleRate) &&
                    audioSampleRateSetting == AudioSampleRateSetting.OverrideSampleRate &&
                    audioSampleRateOverride <= 0)
                {
                    error = "Audio sample-rate override must be positive.";
                    return false;
                }

                return !Manages(ManagedImportFields.TexturePlatformOverrides) || TryValidateOverrides(out error);
            }

            private bool TryValidateOverrides(out string error)
            {
                error = string.Empty;
                var platformNames = new HashSet<string>(StringComparer.Ordinal);
                foreach (TexturePlatformOverride entry in TextureOverrides)
                {
                    if (entry == null)
                    {
                        error = "A texture platform override is missing.";
                        return false;
                    }

                    if (!entry.TryValidate(out error))
                    {
                        return false;
                    }

                    if (!platformNames.Add(entry.PlatformName))
                    {
                        error = $"Texture platform override '{entry.PlatformName}' is duplicated.";
                        return false;
                    }
                }

                return true;
            }

            /// <summary>Adds the given overrides and manages them when the profile has none yet.</summary>
            internal bool TryAddDefaultOverrides(IEnumerable<TexturePlatformOverride> defaults)
            {
                if (textureOverrides != null && textureOverrides.Count > 0)
                {
                    return false;
                }

                textureOverrides = new List<TexturePlatformOverride>(defaults);
                managedFields |= ManagedImportFields.TexturePlatformOverrides;
                return true;
            }

            internal static OptimizationProfile Create(
                string id,
                string displayName,
                int maxTextureSize,
                int textureCompressionQuality,
                float audioQuality,
                AudioClipLoadType audioLoadType,
                TextureImporterCompression textureCompression =
                    TextureImporterCompression.Compressed,
                TextureImporterFormat textureFormat =
                    TextureImporterFormat.Automatic,
                AudioCompressionFormat audioCompressionFormat =
                    AudioCompressionFormat.Vorbis,
                AudioSampleRateSetting audioSampleRateSetting =
                    AudioSampleRateSetting.OptimizeSampleRate,
                int audioSampleRateOverride = 44100,
                float streamingThresholdSeconds = 10f,
                IEnumerable<TexturePlatformOverride> textureOverrides = null,
                AudioClipDefaults clipFlags = null)
            {
                return new OptimizationProfile
                {
                    audioForceToMono = clipFlags?.ForceToMono ?? false,
                    audioPreload = clipFlags?.Preload ?? true,
                    audioLoadInBackground = clipFlags?.LoadInBackground ?? false,
                    decompressMaxSeconds = clipFlags?.DecompressMaxSeconds ?? 0f,
                    managedFields = (textureOverrides == null
                        ? ManagedImportFields.LegacyDefaults
                        : ManagedImportFields.MobileDefaults) |
                        (clipFlags == null ? ManagedImportFields.None : ManagedImportFields.AudioClipFlags),
                    textureOverrides = textureOverrides == null
                        ? new List<TexturePlatformOverride>()
                        : new List<TexturePlatformOverride>(textureOverrides),
                    id = id,
                    displayName = displayName,
                    maxTextureSize = maxTextureSize,
                    textureCompressionQuality = textureCompressionQuality,
                    textureCompression = textureCompression,
                    textureFormat = textureFormat,
                    audioCompressionFormat = audioCompressionFormat,
                    audioQuality = audioQuality,
                    audioSampleRateSetting = audioSampleRateSetting,
                    audioSampleRateOverride = audioSampleRateOverride,
                    audioLoadType = audioLoadType,
                    streamingThresholdSeconds = streamingThresholdSeconds
                };
            }

            /// <summary>Manages the clip flags with these values when the profile does not manage them yet.</summary>
            internal bool TryAdoptClipFlags(AudioClipDefaults flags)
            {
                if (flags == null || Manages(ManagedImportFields.AudioClipFlags))
                {
                    return false;
                }

                audioForceToMono = flags.ForceToMono;
                audioPreload = flags.Preload;
                audioLoadInBackground = flags.LoadInBackground;
                decompressMaxSeconds = flags.DecompressMaxSeconds;
                managedFields |= ManagedImportFields.AudioClipFlags;
                return true;
            }

            /// <summary>Manages Sprite Mode Single for new sprite imports.</summary>
            internal bool TryAdoptSpriteMode()
            {
                if (Manages(ManagedImportFields.TextureSpriteMode))
                {
                    return false;
                }

                managedFields |= ManagedImportFields.TextureSpriteMode;
                return true;
            }
        }

        /// <summary>The per-clip audio flags a built-in profile starts with.</summary>
        internal sealed class AudioClipDefaults
        {
            public AudioClipDefaults(bool forceToMono, bool preload, bool loadInBackground, float decompressMaxSeconds = 0f)
            {
                ForceToMono = forceToMono;
                Preload = preload;
                LoadInBackground = loadInBackground;
                DecompressMaxSeconds = decompressMaxSeconds;
            }

            public bool ForceToMono { get; }
            public bool Preload { get; }
            public bool LoadInBackground { get; }
            public float DecompressMaxSeconds { get; }
        }
    }
}
