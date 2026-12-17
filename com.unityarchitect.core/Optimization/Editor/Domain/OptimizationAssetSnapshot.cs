using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Optimization.Editor
{
    /// <summary>Immutable record of the import settings of the analysed assets.</summary>
    public sealed class OptimizationAssetSnapshot
    {
        private readonly List<AssetRecord> _assets;

        public OptimizationAssetSnapshot(
            DateTime capturedAtUtc,
            string unityVersion,
            OptimizationModels.PlatformDescriptor platform,
            List<AssetRecord> assets)
        {
            CapturedAtUtc = capturedAtUtc;
            UnityVersion = unityVersion;
            Platform = platform;
            _assets = assets ?? new List<AssetRecord>();
        }

        public DateTime CapturedAtUtc { get; }
        public string UnityVersion { get; }
        public OptimizationModels.PlatformDescriptor Platform { get; }
        public IReadOnlyList<AssetRecord> Assets => _assets;

        public sealed class AssetRecord
        {
            public AssetRecord(
                string assetPath,
                string guid,
                OptimizationModels.AssetKind assetKind,
                long sourceBytes)
            {
                AssetPath = assetPath;
                Guid = guid;
                AssetKind = assetKind;
                SourceBytes = sourceBytes;
            }

            public string AssetPath { get; }
            public string Guid { get; }
            public OptimizationModels.AssetKind AssetKind { get; }
            public long SourceBytes { get; }
            internal UnityEngine.Experimental.Rendering.GraphicsFormat ImportedGraphicsFormat { get; set; }
            internal string PolicySource { get; set; }
            internal long NativeMemoryBytes { get; set; }
            internal string StateFingerprint { get; set; }
            internal OptimizationModels.ImporterSettingScope SettingScope
            {
                get;
                set;
            }
            public int Width { get; internal set; }
            public int Height { get; internal set; }
            public bool IsReadable { get; internal set; }
            public bool HasMipMaps { get; internal set; }
            public int MaxTextureSize { get; internal set; }
            public TextureImporterCompression TextureCompression
            {
                get;
                internal set;
            }
            public TextureImporterType TextureType { get; internal set; }
            public int TextureCompressionQuality { get; internal set; }
            public TextureImporterFormat TextureFormat { get; internal set; }
            public float AudioLengthSeconds { get; internal set; }
            public int AudioChannels { get; internal set; }
            public int AudioFrequency { get; internal set; }
            public AudioClipLoadType AudioLoadType { get; internal set; }
            public AudioCompressionFormat AudioCompressionFormat
            {
                get;
                internal set;
            }
            public float AudioQuality { get; internal set; }
            public AudioSampleRateSetting AudioSampleRateSetting
            {
                get;
                internal set;
            }
            public int AudioSampleRateOverride { get; internal set; }
            public bool AudioForceToMono { get; internal set; }
            public bool AudioPreload { get; internal set; }
            public bool AudioLoadInBackground { get; internal set; }
            public SpriteImportMode SpriteImportMode { get; internal set; }

            /// <summary>Sprites the texture is cut into; 1 for a single sprite, 0 for a texture that is no sprite.</summary>
            public int SpriteCount { get; internal set; }

            /// <summary>Source size, alpha and type that platform format rules match against.</summary>
            internal OptimizationModels.TextureFacts SourceFacts { get; set; }

            /// <summary>Texture override state per importer platform name, captured for named-platform policy.</summary>
            internal Dictionary<string, TextureOverrideState> NamedTextureOverrides { get; } =
                new Dictionary<string, TextureOverrideState>(StringComparer.Ordinal);
        }

        /// <summary>Captured texture platform settings for one importer platform name.</summary>
        internal sealed class TextureOverrideState
        {
            public TextureOverrideState(TextureImporterPlatformSettings settings)
            {
                IsOverridden = settings.overridden;
                MaxTextureSize = settings.maxTextureSize;
                Format = settings.format;
                CompressionQuality = settings.compressionQuality;
            }

            public bool IsOverridden { get; }
            public int MaxTextureSize { get; }
            public TextureImporterFormat Format { get; }
            public int CompressionQuality { get; }
        }
    }
}
