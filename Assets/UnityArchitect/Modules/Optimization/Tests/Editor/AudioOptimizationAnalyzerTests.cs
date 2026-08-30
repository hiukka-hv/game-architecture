using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Optimization.Editor.Tests
{
    public sealed class AudioOptimizationAnalyzerTests
    {
        [Test]
        public void Analyze_WhenLongPcmDecompressesOnLoad_RequiresReview()
        {
            var record = new OptimizationAssetSnapshot.AssetRecord(
                "Assets/Audio/Music.wav",
                "guid",
                OptimizationModels.AssetKind.Audio,
                10_000_000L)
            {
                AudioLengthSeconds = 60f,
                AudioChannels = 2,
                AudioFrequency = 44100,
                AudioCompressionFormat = AudioCompressionFormat.PCM,
                AudioLoadType = AudioClipLoadType.DecompressOnLoad,
                AudioQuality = 1f,
                AudioSampleRateSetting =
                    AudioSampleRateSetting.OptimizeSampleRate
            };
            var findings =
                new List<OptimizationModels.OptimizationFinding>();

            new AudioOptimizationAnalyzer().Analyze(
                record,
                OptimizationDefaultProfiles.Create()[0],
                findings);

            Assert.That(findings.Count, Is.EqualTo(3));
            Assert.That(findings.TrueForAll(
                item => item.Safety ==
                    OptimizationModels.ChangeSafety.ReviewRequired),
                Is.True);
            Assert.That(
                findings.TrueForAll(item => item.Proposal != null),
                Is.True);
            Assert.That(
                findings[0].Proposal.Property,
                Is.EqualTo(
                    OptimizationModels.ImporterProperty
                        .AudioCompressionFormat));
            Assert.That(
                findings[1].Proposal.Property,
                Is.EqualTo(
                    OptimizationModels.ImporterProperty.AudioLoadType));
            Assert.That(
                findings[2].Proposal.Property,
                Is.EqualTo(
                    OptimizationModels.ImporterProperty.AudioQuality));
        }

        [Test]
        public void Analyze_WhenSampleRateExceedsOverride_ProposesPair()
        {
            var record = new OptimizationAssetSnapshot.AssetRecord(
                "Assets/Audio/Effect.wav",
                "guid",
                OptimizationModels.AssetKind.Audio,
                1024L)
            {
                AudioLengthSeconds = 5f,
                AudioChannels = 1,
                AudioFrequency = 44100,
                AudioCompressionFormat = AudioCompressionFormat.Vorbis,
                AudioLoadType = AudioClipLoadType.CompressedInMemory,
                AudioQuality = 0.7f,
                AudioSampleRateSetting =
                    AudioSampleRateSetting.PreserveSampleRate,
                AudioSampleRateOverride = 0
            };
            OptimizationModels.OptimizationProfile profile =
                OptimizationModels.OptimizationProfile.Create(
                    "audio-sample-rate",
                    "Audio Sample Rate",
                    2048,
                    70,
                    0.7f,
                    AudioClipLoadType.CompressedInMemory,
                    audioSampleRateSetting:
                        AudioSampleRateSetting.OverrideSampleRate,
                    audioSampleRateOverride: 22050);
            var findings =
                new List<OptimizationModels.OptimizationFinding>();

            new AudioOptimizationAnalyzer().Analyze(record, profile, findings);

            Assert.That(findings, Has.Count.EqualTo(2));
            Assert.That(findings[0].Proposal.Property, Is.EqualTo(
                OptimizationModels.ImporterProperty.AudioSampleRateSetting));
            Assert.That(findings[1].Proposal.Property, Is.EqualTo(
                OptimizationModels.ImporterProperty.AudioSampleRateOverride));
        }
    }
}
