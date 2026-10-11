using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Optimization.Editor
{
    internal sealed class AudioOptimizationAnalyzer
    {
        internal void AnalyzeObservations(
            OptimizationAssetSnapshot.AssetRecord record,
            List<OptimizationModels.OptimizationFinding> findings)
        {
            if (record == null || findings == null ||
                record.AssetKind != OptimizationModels.AssetKind.Audio)
            {
                return;
            }

            if (record.AudioCompressionFormat == AudioCompressionFormat.PCM)
            {
                findings.Add(new OptimizationModels.OptimizationFinding(
                    "audio.pcm", record.AssetPath, record.AssetKind,
                    OptimizationModels.FindingSeverity.Information,
                    OptimizationModels.ChangeSafety.ManualAction,
                    OptimizationModels.EvidenceKind.Calculated,
                    "Audio defaults use PCM",
                    "Review whether compression suits this clip. Measure build size and audition quality and playback latency.",
                    0L, 0L));
            }

            if (record.AudioLoadType == AudioClipLoadType.DecompressOnLoad)
            {
                findings.Add(new OptimizationModels.OptimizationFinding(
                    "audio.decompress", record.AssetPath, record.AssetKind,
                    OptimizationModels.FindingSeverity.Information,
                    OptimizationModels.ChangeSafety.ManualAction,
                    OptimizationModels.EvidenceKind.Calculated,
                    "Audio defaults decompress on load",
                    "The decoded clip occupies memory while loaded. Review clip duration and concurrent voices before choosing Compressed In Memory or Streaming; measure CPU, I/O and latency on device.",
                    0L, 0L));
            }

        }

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
                    "Compression changes require rebuilding to measure size; latency and quality must be " +
                    "auditioned for this clip's role.",
                    0L,
                    0L,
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
                    0L,
                    0L,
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
                    0L,
                    0L,
                    new OptimizationModels.OptimizationChangeProposal(
                        OptimizationModels.ImporterProperty.AudioQuality,
                        record.SettingScope,
                        OptimizationModels.OptimizationPropertyValue
                            .FromFloat(record.AudioQuality),
                        OptimizationModels.OptimizationPropertyValue
                            .FromFloat(profile.AudioQuality))));
            }

            bool shouldOptimizeSampleRate =
                profile.AudioSampleRateSetting ==
                    AudioSampleRateSetting.OptimizeSampleRate &&
                record.AudioSampleRateSetting ==
                    AudioSampleRateSetting.PreserveSampleRate;
            bool shouldOverrideSampleRate =
                profile.AudioSampleRateSetting ==
                    AudioSampleRateSetting.OverrideSampleRate &&
                (record.AudioFrequency > profile.AudioSampleRateOverride ||
                 (record.AudioSampleRateSetting ==
                      AudioSampleRateSetting.OverrideSampleRate &&
                  record.AudioSampleRateOverride >
                      profile.AudioSampleRateOverride));
            if (shouldOptimizeSampleRate || shouldOverrideSampleRate)
            {
                if (record.AudioSampleRateSetting !=
                    profile.AudioSampleRateSetting)
                {
                    findings.Add(new OptimizationModels.OptimizationFinding(
                        "audio.sample-rate-setting",
                        record.AssetPath,
                        record.AssetKind,
                        OptimizationModels.FindingSeverity.Information,
                        OptimizationModels.ChangeSafety.ReviewRequired,
                        OptimizationModels.EvidenceKind.Estimated,
                        "Audio sample-rate policy differs from profile",
                        $"Current setting is {record.AudioSampleRateSetting}; " +
                        $"profile setting is {profile.AudioSampleRateSetting}. " +
                        "Review audible detail before applying.",
                        0L,
                        0L,
                        new OptimizationModels.OptimizationChangeProposal(
                            OptimizationModels.ImporterProperty
                                .AudioSampleRateSetting,
                            record.SettingScope,
                            OptimizationModels.OptimizationPropertyValue
                                .FromInteger(
                                    (int)record.AudioSampleRateSetting),
                            OptimizationModels.OptimizationPropertyValue
                                .FromInteger(
                                    (int)profile.AudioSampleRateSetting))));
                }

                if (profile.AudioSampleRateSetting ==
                        AudioSampleRateSetting.OverrideSampleRate &&
                    record.AudioSampleRateOverride !=
                        profile.AudioSampleRateOverride)
                {
                    findings.Add(new OptimizationModels.OptimizationFinding(
                        "audio.sample-rate-override",
                        record.AssetPath,
                        record.AssetKind,
                        OptimizationModels.FindingSeverity.Information,
                        OptimizationModels.ChangeSafety.ReviewRequired,
                        OptimizationModels.EvidenceKind.Estimated,
                        "Audio sample rate exceeds profile override",
                        $"Current override is " +
                        $"{record.AudioSampleRateOverride} Hz; profile " +
                        $"override is {profile.AudioSampleRateOverride} Hz. " +
                        "Review audible detail before applying.",
                        0L,
                        0L,
                        new OptimizationModels.OptimizationChangeProposal(
                            OptimizationModels.ImporterProperty
                                .AudioSampleRateOverride,
                            record.SettingScope,
                            OptimizationModels.OptimizationPropertyValue
                                .FromInteger(
                                    record.AudioSampleRateOverride),
                            OptimizationModels.OptimizationPropertyValue
                                .FromInteger(
                                    profile.AudioSampleRateOverride))));
                }
            }
        }
    }
}
