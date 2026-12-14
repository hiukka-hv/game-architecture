using System;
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
                float streamingThresholdSeconds = 10f)
            {
                return new OptimizationProfile
                {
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
        }
    }
}
