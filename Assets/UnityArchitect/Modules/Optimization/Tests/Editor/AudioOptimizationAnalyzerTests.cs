using System.Collections.Generic;
using NUnit.Framework;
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
                AudioQuality = 1f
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
    }
}
