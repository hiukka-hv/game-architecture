using System.Collections.Generic;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Optimization.Editor
{
    internal sealed class AudioOptimizationAnalyzer
    {
        public void Analyze(
            OptimizationAssetSnapshot.AssetRecord record,
            OptimizationModels.OptimizationProfile profile,
            List<OptimizationModels.OptimizationFinding> findings)
        {
            if (record == null || profile == null || findings == null ||
                record.AssetKind != OptimizationModels.AssetKind.Audio)
            {
                return;
            }

            long decodedBytes = AudioSizeEstimator.EstimateDecodedBytes(
                record.AudioLengthSeconds,
                record.AudioChannels,
                record.AudioFrequency);
            long compressedBytes = AudioSizeEstimator.EstimateCompressedBytes(
                record.SourceBytes,
                profile.AudioQuality);

            if (record.AudioCompressionFormat ==
                AudioCompressionFormat.PCM)
            {
                findings.Add(new OptimizationModels.OptimizationFinding(
                    "audio.compression",
                    record.AssetPath,
                    record.AssetKind,
                    OptimizationModels.FindingSeverity.Warning,
                    OptimizationModels.ChangeSafety.ReviewRequired,
                    OptimizationModels.EvidenceKind.Estimated,
                    "Audio is stored as PCM",
                    "Vorbis can reduce size, but latency and quality must be " +
                    "auditioned for this clip's role.",
                    decodedBytes,
                    compressedBytes));
            }

            if (record.AudioLengthSeconds >=
                    profile.StreamingThresholdSeconds &&
                record.AudioLoadType == AudioClipLoadType.DecompressOnLoad)
            {
                findings.Add(new OptimizationModels.OptimizationFinding(
                    "audio.load-type",
                    record.AssetPath,
                    record.AssetKind,
                    OptimizationModels.FindingSeverity.Warning,
                    OptimizationModels.ChangeSafety.ReviewRequired,
                    OptimizationModels.EvidenceKind.Estimated,
                    "Long audio decompresses on load",
                    "Review Streaming or Compressed In Memory for long " +
                    "content; validate playback latency and I/O on device.",
                    decodedBytes,
                    compressedBytes));
            }

            if (record.AudioQuality > profile.AudioQuality + 0.01f)
            {
                findings.Add(new OptimizationModels.OptimizationFinding(
                    "audio.quality",
                    record.AssetPath,
                    record.AssetKind,
                    OptimizationModels.FindingSeverity.Information,
                    OptimizationModels.ChangeSafety.ReviewRequired,
                    OptimizationModels.EvidenceKind.Estimated,
                    "Audio quality exceeds profile",
                    $"Current quality is {record.AudioQuality:0.00}; " +
                    $"profile quality is {profile.AudioQuality:0.00}.",
                    record.SourceBytes,
                    compressedBytes));
            }
        }
    }
}
