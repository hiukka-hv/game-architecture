using System;
using System.Collections.Generic;
using UnityEditor;

namespace UnityArchitect.Platforms.Unity.Optimization.Editor
{
    internal sealed class OptimizationSizeSnapshot
    {
        internal sealed class AssetEntry
        {
            public AssetEntry(
                string assetPath,
                string assetGuid,
                OptimizationModels.AssetKind assetKind,
                long sourceBytes,
                long nativeMemoryBytes,
                long estimatedImportedBytes,
                bool hasPackedMeasurement,
                long packedBytes)
            {
                AssetPath = assetPath ?? string.Empty;
                AssetGuid = assetGuid ?? string.Empty;
                AssetKind = assetKind;
                SourceBytes = Math.Max(0L, sourceBytes);
                NativeMemoryBytes = Math.Max(0L, nativeMemoryBytes);
                EstimatedImportedBytes = Math.Max(0L, estimatedImportedBytes);
                HasPackedMeasurement = hasPackedMeasurement;
                PackedBytes = Math.Max(0L, packedBytes);
            }

            public string AssetPath { get; }
            public string AssetGuid { get; }
            public OptimizationModels.AssetKind AssetKind { get; }
            public long SourceBytes { get; }
            public long NativeMemoryBytes { get; }
            public long EstimatedImportedBytes { get; }
            public bool HasPackedMeasurement { get; }
            public long PackedBytes { get; }

            public long ImpactBytes
            {
                get
                {
                    if (HasPackedMeasurement)
                    {
                        return PackedBytes;
                    }

                    return NativeMemoryBytes > 0L
                        ? NativeMemoryBytes
                        : EstimatedImportedBytes;
                }
            }

            public OptimizationModels.EvidenceKind ImpactEvidence =>
                HasPackedMeasurement || NativeMemoryBytes > 0L
                    ? OptimizationModels.EvidenceKind.Measured
                    : OptimizationModels.EvidenceKind.Estimated;
        }

        internal sealed class BuildMeasurement
        {
            private readonly Dictionary<string, long> _packedBytesByPath;

            public BuildMeasurement(
                bool isAvailable,
                bool matchesTarget,
                bool hasPackedAssetDetails,
                BuildTarget target,
                BuildTargetGroup group,
                DateTime buildEndedAtUtc,
                long totalBytes,
                string outputPath,
                string sourceLabel,
                string status,
                IDictionary<string, long> packedBytesByPath)
            {
                IsAvailable = isAvailable;
                MatchesTarget = matchesTarget;
                HasPackedAssetDetails = hasPackedAssetDetails;
                Target = target;
                Group = group;
                BuildEndedAtUtc = buildEndedAtUtc;
                TotalBytes = Math.Max(0L, totalBytes);
                OutputPath = outputPath ?? string.Empty;
                SourceLabel = sourceLabel ?? string.Empty;
                Status = status ?? string.Empty;
                _packedBytesByPath = new Dictionary<string, long>(
                    StringComparer.OrdinalIgnoreCase);

                if (packedBytesByPath == null)
                {
                    return;
                }

                foreach (KeyValuePair<string, long> pair in packedBytesByPath)
                {
                    string path = NormalizeAssetPath(pair.Key);
                    if (!string.IsNullOrEmpty(path))
                    {
                        long safeBytes = Math.Max(0L, pair.Value);
                        _packedBytesByPath.TryGetValue(
                            path,
                            out long currentBytes);
                        _packedBytesByPath[path] =
                            currentBytes >= long.MaxValue - safeBytes
                                ? long.MaxValue
                                : currentBytes + safeBytes;
                    }
                }
            }

            public bool IsAvailable { get; }
            public bool MatchesTarget { get; }
            public bool HasPackedAssetDetails { get; }
            public BuildTarget Target { get; }
            public BuildTargetGroup Group { get; }
            public DateTime BuildEndedAtUtc { get; }
            public long TotalBytes { get; }
            public string OutputPath { get; }
            public string SourceLabel { get; }
            public string Status { get; }
            public IReadOnlyDictionary<string, long> PackedBytesByPath =>
                _packedBytesByPath;

            public bool TryGetPackedBytes(string assetPath, out long bytes)
            {
                return _packedBytesByPath.TryGetValue(
                    NormalizeAssetPath(assetPath),
                    out bytes);
            }

            public static BuildMeasurement Unavailable(
                BuildTarget target,
                BuildTargetGroup group,
                string status)
            {
                return new BuildMeasurement(
                    false,
                    false,
                    false,
                    target,
                    group,
                    default(DateTime),
                    0L,
                    string.Empty,
                    "Unavailable",
                    status,
                    null);
            }

            private static string NormalizeAssetPath(string value)
            {
                return (value ?? string.Empty).Replace('\\', '/').Trim();
            }
        }

        internal sealed class Budget
        {
            public Budget(
                string configuredPlatformId,
                string analysisPlatformId,
                bool isConfigured,
                bool isExactMatch,
                long totalBuildBytes,
                long textureTotalBytes,
                long audioTotalBytes,
                long singleAssetBytes)
            {
                ConfiguredPlatformId = configuredPlatformId ?? string.Empty;
                AnalysisPlatformId = analysisPlatformId ?? string.Empty;
                IsConfigured = isConfigured;
                IsExactMatch = isExactMatch;
                TotalBuildBytes = Math.Max(0L, totalBuildBytes);
                TextureTotalBytes = Math.Max(0L, textureTotalBytes);
                AudioTotalBytes = Math.Max(0L, audioTotalBytes);
                SingleAssetBytes = Math.Max(0L, singleAssetBytes);
            }

            public string ConfiguredPlatformId { get; }
            public string AnalysisPlatformId { get; }
            public bool IsConfigured { get; }
            public bool IsExactMatch { get; }
            public long TotalBuildBytes { get; }
            public long TextureTotalBytes { get; }
            public long AudioTotalBytes { get; }
            public long SingleAssetBytes { get; }
            public bool IsEnabled =>
                TotalBuildBytes > 0L ||
                TextureTotalBytes > 0L ||
                AudioTotalBytes > 0L ||
                SingleAssetBytes > 0L;

            public static Budget Unconfigured(string analysisPlatformId)
            {
                return new Budget(
                    string.Empty,
                    analysisPlatformId,
                    false,
                    false,
                    0L,
                    0L,
                    0L,
                    0L);
            }
        }

        internal static bool TryCompareBuilds(
            BuildMeasurement baseline, BuildMeasurement current,
            out long savedBytes, out string reason)
        {
            savedBytes = 0L;
            reason = string.Empty;
            if (baseline == null || current == null || !baseline.IsAvailable ||
                !current.IsAvailable || !current.MatchesTarget ||
                baseline.Target != current.Target)
            {
                reason = "Capture a baseline and rebuild the same target before comparing.";
                return false;
            }
            if (current.BuildEndedAtUtc <= baseline.BuildEndedAtUtc)
            {
                reason = "A newer successful build is required. Analyze again after rebuilding.";
                return false;
            }
            savedBytes = baseline.TotalBytes - current.TotalBytes;
            return true;
        }

        private readonly List<AssetEntry> _assets;

        public OptimizationSizeSnapshot(
            IEnumerable<AssetEntry> assets,
            BuildMeasurement build,
            Budget budget,
            long sourceBytes,
            long nativeMemoryBytes,
            long estimatedImportedBytes,
            long mappedPackedBytes,
            int mappedPackedAssetCount)
        {
            _assets = assets == null
                ? new List<AssetEntry>()
                : new List<AssetEntry>(assets);
            Build = build ?? throw new ArgumentNullException(nameof(build));
            ActiveBudget = budget ??
                throw new ArgumentNullException(nameof(budget));
            SourceBytes = Math.Max(0L, sourceBytes);
            NativeMemoryBytes = Math.Max(0L, nativeMemoryBytes);
            EstimatedImportedBytes = Math.Max(0L, estimatedImportedBytes);
            MappedPackedBytes = Math.Max(0L, mappedPackedBytes);
            MappedPackedAssetCount = Math.Max(0, mappedPackedAssetCount);
        }

        public IReadOnlyList<AssetEntry> Assets => _assets;
        public BuildMeasurement Build { get; }
        public Budget ActiveBudget { get; }
        public long SourceBytes { get; }
        public long NativeMemoryBytes { get; }
        public long EstimatedImportedBytes { get; }
        public long MappedPackedBytes { get; }
        public int MappedPackedAssetCount { get; }
    }
}
