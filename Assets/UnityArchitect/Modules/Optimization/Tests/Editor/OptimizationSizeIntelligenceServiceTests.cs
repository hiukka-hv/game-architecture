using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Optimization.Editor.Tests
{
    public sealed class OptimizationSizeIntelligenceServiceTests
    {
        [Test]
        public void Analyze_RanksPackedMeasurementBeforeNativeAndEstimate()
        {
            OptimizationAssetSnapshot snapshot = CreateSnapshot(
                CreateTexture("Assets/Packed.png", 10L, 0L),
                CreateAudio("Assets/Native.wav", 100L, 1000L));
            OptimizationSizeSnapshot.BuildMeasurement build = CreateBuild(
                true,
                true,
                new Dictionary<string, long>
                {
                    { "Assets/Packed.png", 50L }
                });
            var findings = new List<
                OptimizationModels.OptimizationFinding>();

            OptimizationSizeSnapshot result =
                new OptimizationSizeIntelligenceService().Analyze(
                    snapshot,
                    build,
                    OptimizationSizeSnapshot.Budget.Unconfigured(
                        snapshot.Platform.Id),
                    findings);

            Assert.That(result.Assets[0].AssetPath,
                Is.EqualTo("Assets/Packed.png"));
            Assert.That(result.Assets[0].HasPackedMeasurement, Is.True);
            Assert.That(result.Assets[0].ImpactEvidence,
                Is.EqualTo(OptimizationModels.EvidenceKind.Measured));
            Assert.That(result.Assets[1].NativeMemoryBytes,
                Is.EqualTo(1000L));
            Assert.That(result.MappedPackedAssetCount, Is.EqualTo(1));
        }

        [Test]
        public void Analyze_WhenMeasuredBudgetsAreExceeded_AddsWarnings()
        {
            OptimizationAssetSnapshot snapshot = CreateSnapshot(
                CreateTexture("Assets/Texture.png", 100L, 200L),
                CreateAudio("Assets/Audio.wav", 100L, 200L));
            OptimizationSizeSnapshot.BuildMeasurement build = CreateBuild(
                true,
                true,
                new Dictionary<string, long>
                {
                    { "Assets/Texture.png", 150L },
                    { "Assets/Audio.wav", 80L }
                },
                500L);
            var budget = new OptimizationSizeSnapshot.Budget(
                snapshot.Platform.Id,
                snapshot.Platform.Id,
                true,
                true,
                400L,
                100L,
                100L,
                100L);
            var findings = new List<
                OptimizationModels.OptimizationFinding>();

            new OptimizationSizeIntelligenceService().Analyze(
                snapshot,
                build,
                budget,
                findings);

            Assert.That(HasRule(findings, "size.budget.total-build"), Is.True);
            Assert.That(HasRule(findings, "size.budget.mapped-textures"),
                Is.True);
            Assert.That(HasRule(findings, "size.budget.mapped-audio"),
                Is.False);
            Assert.That(HasRule(findings, "size.budget.single-asset"),
                Is.True);
        }

        [Test]
        public void Analyze_WhenReportTargetDiffers_RequiresMatchingBuild()
        {
            OptimizationAssetSnapshot snapshot = CreateSnapshot(
                CreateTexture("Assets/Texture.png", 100L, 200L));
            OptimizationSizeSnapshot.BuildMeasurement build = CreateBuild(
                false,
                true,
                new Dictionary<string, long>
                {
                    { "Assets/Texture.png", 150L }
                },
                500L);
            var budget = new OptimizationSizeSnapshot.Budget(
                "*",
                snapshot.Platform.Id,
                true,
                false,
                400L,
                0L,
                0L,
                0L);
            var findings = new List<
                OptimizationModels.OptimizationFinding>();

            new OptimizationSizeIntelligenceService().Analyze(
                snapshot,
                build,
                budget,
                findings);

            Assert.That(
                HasRule(findings, "size.budget.report-required"),
                Is.True);
            Assert.That(
                HasRule(findings, "size.budget.total-build"),
                Is.False);
        }

        [Test]
        public void Analyze_WhenPackedDetailIsMissing_DoesNotPassCategoryBudget()
        {
            OptimizationAssetSnapshot snapshot = CreateSnapshot(
                CreateTexture("Assets/Texture.png", 100L, 200L));
            OptimizationSizeSnapshot.BuildMeasurement build = CreateBuild(
                true,
                false,
                null,
                500L);
            var budget = new OptimizationSizeSnapshot.Budget(
                snapshot.Platform.Id,
                snapshot.Platform.Id,
                true,
                true,
                0L,
                100L,
                0L,
                0L);
            var findings = new List<
                OptimizationModels.OptimizationFinding>();

            OptimizationSizeSnapshot result =
                new OptimizationSizeIntelligenceService().Analyze(
                    snapshot,
                    build,
                    budget,
                    findings);

            Assert.That(result.MappedPackedAssetCount, Is.Zero);
            Assert.That(
                HasRule(
                    findings,
                    "size.budget.packed-details-required"),
                Is.True);
            Assert.That(
                HasRule(findings, "size.budget.mapped-textures"),
                Is.False);
        }

        private static OptimizationAssetSnapshot CreateSnapshot(
            params OptimizationAssetSnapshot.AssetRecord[] assets)
        {
            var platform = new OptimizationModels.PlatformDescriptor(
                "ExampleTarget",
                "Example Target",
                BuildTarget.StandaloneWindows64,
                BuildTargetGroup.Standalone,
                "Standalone",
                true,
                true);
            return new OptimizationAssetSnapshot(
                new DateTime(2026, 8, 31, 12, 0, 0, DateTimeKind.Utc),
                "2021.3",
                platform,
                new List<OptimizationAssetSnapshot.AssetRecord>(assets));
        }

        private static OptimizationAssetSnapshot.AssetRecord CreateTexture(
            string path,
            long sourceBytes,
            long nativeBytes)
        {
            return new OptimizationAssetSnapshot.AssetRecord(
                path,
                path,
                OptimizationModels.AssetKind.Texture,
                sourceBytes)
            {
                NativeMemoryBytes = nativeBytes,
                Width = 32,
                Height = 32,
                TextureCompression =
                    TextureImporterCompression.Compressed
            };
        }

        private static OptimizationAssetSnapshot.AssetRecord CreateAudio(
            string path,
            long sourceBytes,
            long nativeBytes)
        {
            return new OptimizationAssetSnapshot.AssetRecord(
                path,
                path,
                OptimizationModels.AssetKind.Audio,
                sourceBytes)
            {
                NativeMemoryBytes = nativeBytes,
                AudioLengthSeconds = 1f,
                AudioChannels = 2,
                AudioFrequency = 44100,
                AudioLoadType = AudioClipLoadType.CompressedInMemory,
                AudioCompressionFormat = AudioCompressionFormat.Vorbis,
                AudioQuality = 0.5f
            };
        }

        private static OptimizationSizeSnapshot.BuildMeasurement CreateBuild(
            bool matchesTarget,
            bool hasPackedDetails,
            IDictionary<string, long> packedBytes,
            long totalBytes = 1000L)
        {
            return new OptimizationSizeSnapshot.BuildMeasurement(
                true,
                matchesTarget,
                hasPackedDetails,
                matchesTarget
                    ? BuildTarget.StandaloneWindows64
                    : BuildTarget.WebGL,
                matchesTarget
                    ? BuildTargetGroup.Standalone
                    : BuildTargetGroup.WebGL,
                new DateTime(2026, 8, 31, 12, 0, 0, DateTimeKind.Utc),
                totalBytes,
                "Build/Example",
                "Test BuildReport",
                matchesTarget ? "Matching report." : "Mismatched report.",
                packedBytes);
        }

        private static bool HasRule(
            IReadOnlyList<OptimizationModels.OptimizationFinding> findings,
            string ruleId)
        {
            for (int index = 0; index < findings.Count; index++)
            {
                if (string.Equals(
                        findings[index].RuleId,
                        ruleId,
                        StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
