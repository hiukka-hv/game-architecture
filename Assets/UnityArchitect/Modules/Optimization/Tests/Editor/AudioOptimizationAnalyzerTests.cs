using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Optimization.Editor.Tests
{
    public sealed class AudioOptimizationAnalyzerTests
    {
        [Test]
        public void Observations_ReportCostsWithoutAddingConflictingChanges()
        {
            var record = new OptimizationAssetSnapshot.AssetRecord(
                "Assets/Test", "test", OptimizationModels.AssetKind.Audio, 0L)
            {
                AudioCompressionFormat = AudioCompressionFormat.PCM, AudioLoadType = AudioClipLoadType.DecompressOnLoad
            };
            var findings = new List<OptimizationModels.OptimizationFinding>();
            new AudioOptimizationAnalyzer().AnalyzeObservations(record, findings);
            Assert.That(findings.Count, Is.EqualTo(2));
            Assert.That(findings.TrueForAll(item => item.Proposal == null), Is.True);
            Assert.That(findings.TrueForAll(item => item.EstimatedSavingsBytes == 0), Is.True);
        }

        [TestCase(0.5f, false)]
        [TestCase(3f, true)]
        public void Analyze_WhenEffectRunsPastItsLimit_SuggestsAnotherProfile(float seconds, bool expected)
        {
            var record = new OptimizationAssetSnapshot.AssetRecord(
                "Assets/Audio/Sfx/Fire.wav", "guid", OptimizationModels.AssetKind.Audio, 0L)
            {
                AudioLengthSeconds = seconds,
                AudioLoadType = AudioClipLoadType.DecompressOnLoad,
                AudioCompressionFormat = AudioCompressionFormat.Vorbis
            };
            OptimizationModels.OptimizationProfile sfx = OptimizationDefaultProfiles.Create()
                .Find(profile => profile.Id == OptimizationDefaultProfiles.SfxId);
            var findings = new List<OptimizationModels.OptimizationFinding>();
            new AudioOptimizationAnalyzer().Analyze(record, sfx, findings);
            Assert.That(findings.Exists(item => item.RuleId == "audio.effect-too-long"), Is.EqualTo(expected));
        }

        [TestCase(0.1f)]
        [TestCase(120f)]
        public void EvaluatePolicy_WhenLoadTypeManaged_DoesNotDependOnClipDuration(float duration)
        {
            OptimizationAssetSnapshot.AssetRecord record = new OptimizationAssetSnapshot.AssetRecord(
                "Assets/Audio/Test.wav", "guid", OptimizationModels.AssetKind.Audio, 0L)
            {
                AudioLengthSeconds = duration,
                AudioLoadType = AudioClipLoadType.DecompressOnLoad
            };
            IReadOnlyList<OptimizationModels.OptimizationFinding> changes = OptimizationImportPolicy.Evaluate(
                record, OptimizationDefaultProfiles.Create()[0]);
            bool found = false;
            foreach (OptimizationModels.OptimizationFinding finding in changes)
            {
                if (finding.Proposal.Property == OptimizationModels.ImporterProperty.AudioLoadType)
                {
                    found = true;
                    Assert.That(finding.Proposal.DesiredValue.IntegerValue,
                        Is.EqualTo((int)AudioClipLoadType.CompressedInMemory));
                }
            }
            Assert.That(found, Is.True);
        }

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
