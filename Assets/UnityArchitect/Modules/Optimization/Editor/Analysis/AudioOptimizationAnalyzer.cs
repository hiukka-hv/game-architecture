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
                    AudioCompressionFormat.PCM &&
                profile.AudioCompressionFormat !=
                    record.AudioCompressionFormat)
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
                    compressedBytes,
                    new OptimizationModels.OptimizationChangeProposal(
                        OptimizationModels.ImporterProperty
                            .AudioCompressionFormat,
                        record.SettingScope,
                        OptimizationModels.OptimizationPropertyValue
                            .FromInteger(
                                (int)record.AudioCompressionFormat),
                        OptimizationModels.OptimizationPropertyValue
                            .FromInteger(
                                (int)profile.AudioCompressionFormat))));
            }

            if (record.AudioLengthSeconds >=
                    profile.StreamingThresholdSeconds &&
                record.AudioLoadType == AudioClipLoadType.DecompressOnLoad &&
                profile.AudioLoadType != record.AudioLoadType)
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
                    compressedBytes,
                    new OptimizationModels.OptimizationChangeProposal(
                        OptimizationModels.ImporterProperty.AudioLoadType,
                        record.SettingScope,
                        OptimizationModels.OptimizationPropertyValue
                            .FromInteger((int)record.AudioLoadType),
                        OptimizationModels.OptimizationPropertyValue
                            .FromInteger((int)profile.AudioLoadType))));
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
                    compressedBytes,
                    new OptimizationModels.OptimizationChangeProposal(
                        OptimizationModels.ImporterProperty.AudioQuality,
                        record.SettingScope,
                        OptimizationModels.OptimizationPropertyValue
                            .FromFloat(record.AudioQuality),
                        OptimizationModels.OptimizationPropertyValue
                            .FromFloat(profile.AudioQuality))));
            }
        }
    }
}
