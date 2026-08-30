using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Optimization.Editor
{
    public static class OptimizationModels
    {
        public enum AssetKind
        {
            Unknown,
            Texture,
            Audio,
            Build
        }

        public enum FindingSeverity
        {
            Information,
            Warning,
            Error
        }

        public enum ChangeSafety
        {
            Safe,
            ReviewRequired,
            ManualAction
        }

        public enum EvidenceKind
        {
            Calculated,
            Estimated,
            Measured
        }

        public enum ChangeKind
        {
            TextureSettings,
            AudioSettings
        }

        [Serializable]
        public sealed class OptimizationProfile
        {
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
            private float streamingThresholdSeconds = 10f;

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

            internal static OptimizationProfile Create(
                string id,
                string displayName,
                int maxTextureSize,
                int textureCompressionQuality,
                float audioQuality,
                AudioClipLoadType audioLoadType)
            {
                return new OptimizationProfile
                {
                    id = id,
                    displayName = displayName,
                    maxTextureSize = maxTextureSize,
                    textureCompressionQuality = textureCompressionQuality,
                    audioQuality = audioQuality,
                    audioLoadType = audioLoadType
                };
            }
        }

        [Serializable]
        public sealed class OptimizationPathRule
        {
            [SerializeField]
            private string pathPrefix = "Assets/";

            [SerializeField]
            private AssetKind assetKind = AssetKind.Unknown;

            [SerializeField]
            private string profileId = "balanced";

            [SerializeField]
            private bool isExcluded;

            public string PathPrefix => pathPrefix;
            public AssetKind AssetKind => assetKind;
            public string ProfileId => profileId;
            public bool IsExcluded => isExcluded;

            internal static OptimizationPathRule Create(
                string pathPrefix,
                AssetKind assetKind,
                string profileId,
                bool isExcluded)
            {
                return new OptimizationPathRule
                {
                    pathPrefix = pathPrefix,
                    assetKind = assetKind,
                    profileId = profileId,
                    isExcluded = isExcluded
                };
            }
        }

        [Serializable]
        public sealed class PlatformDescriptor
        {
            public PlatformDescriptor(
                string id,
                string displayName,
                BuildTarget target,
                BuildTargetGroup group,
                string importerPlatformName,
                bool isActive,
                bool isSupported)
            {
                Id = id;
                DisplayName = displayName;
                Target = target;
                Group = group;
                ImporterPlatformName = importerPlatformName;
                IsActive = isActive;
                IsSupported = isSupported;
            }

            public string Id { get; }
            public string DisplayName { get; }
            public BuildTarget Target { get; }
            public BuildTargetGroup Group { get; }
            public string ImporterPlatformName { get; }
            public bool IsActive { get; }
            public bool IsSupported { get; }
        }

        [Serializable]
        public sealed class EvidenceEntry
        {
            public EvidenceEntry(
                string id,
                string title,
                string documentationUrl,
                string applicability,
                string verifiedDate)
            {
                Id = id;
                Title = title;
                DocumentationUrl = documentationUrl;
                Applicability = applicability;
                VerifiedDate = verifiedDate;
            }

            public string Id { get; }
            public string Title { get; }
            public string DocumentationUrl { get; }
            public string Applicability { get; }
            public string VerifiedDate { get; }
        }

        [Serializable]
        public sealed class OptimizationFinding
        {
            public OptimizationFinding(
                string ruleId,
                string assetPath,
                AssetKind assetKind,
                FindingSeverity severity,
                ChangeSafety safety,
                EvidenceKind evidenceKind,
                string title,
                string details,
                long currentBytes,
                long estimatedBytes)
            {
                RuleId = ruleId;
                AssetPath = assetPath;
                AssetKind = assetKind;
                Severity = severity;
                Safety = safety;
                EvidenceKind = evidenceKind;
                Title = title;
                Details = details;
                CurrentBytes = currentBytes;
                EstimatedBytes = estimatedBytes;
            }

            public string RuleId { get; }
            public string AssetPath { get; }
            public AssetKind AssetKind { get; }
            public FindingSeverity Severity { get; }
            public ChangeSafety Safety { get; }
            public EvidenceKind EvidenceKind { get; }
            public string Title { get; }
            public string Details { get; }
            public long CurrentBytes { get; }
            public long EstimatedBytes { get; }
            public long EstimatedSavingsBytes =>
                Math.Max(0L, CurrentBytes - EstimatedBytes);
        }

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

        [Serializable]
        public sealed class AnalysisResult
        {
            private readonly List<OptimizationFinding> _findings;

            public AnalysisResult(
                OptimizationAssetSnapshot snapshot,
                List<OptimizationFinding> findings)
            {
                Snapshot = snapshot;
                _findings = findings ?? new List<OptimizationFinding>();
            }

            public OptimizationAssetSnapshot Snapshot { get; }
            public IReadOnlyList<OptimizationFinding> Findings => _findings;
        }
    }
}
