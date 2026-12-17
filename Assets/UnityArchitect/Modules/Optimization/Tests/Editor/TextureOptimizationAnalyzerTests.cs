using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Experimental.Rendering;

namespace UnityArchitect.Platforms.Unity.Optimization.Editor.Tests
{
    public sealed class TextureOptimizationAnalyzerTests
    {
        [Test]
        public void Observations_ReportCostsWithoutAddingConflictingChanges()
        {
            var record = new OptimizationAssetSnapshot.AssetRecord(
                "Assets/Test", "test", OptimizationModels.AssetKind.Texture, 0L)
            {
                IsReadable = true, TextureCompression = TextureImporterCompression.Uncompressed
            };
            var findings = new List<OptimizationModels.OptimizationFinding>();
            new TextureOptimizationAnalyzer().AnalyzeObservations(record, findings);
            Assert.That(findings.Count, Is.EqualTo(2));
            Assert.That(findings.TrueForAll(item => item.Proposal == null), Is.True);
            Assert.That(findings.TrueForAll(item => item.EstimatedSavingsBytes == 0), Is.True);
        }

        [TestCase(1, true)]
        [TestCase(3, false)]
        public void Observations_WhenSheetHoldsOneSprite_SuggestsSingleManually(int spriteCount, bool expected)
        {
            var record = new OptimizationAssetSnapshot.AssetRecord(
                "Assets/Bg.png", "test", OptimizationModels.AssetKind.Texture, 0L)
            {
                SpriteImportMode = SpriteImportMode.Multiple, SpriteCount = spriteCount
            };
            var findings = new List<OptimizationModels.OptimizationFinding>();
            new TextureOptimizationAnalyzer().AnalyzeObservations(record, findings);
            OptimizationModels.OptimizationFinding finding =
                findings.Find(item => item.RuleId == "texture.sprite-multiple-single");
            Assert.That(finding != null, Is.EqualTo(expected));
            Assert.That(finding?.Proposal, Is.Null);
        }

        [Test]
        public void EstimatePayload_WhenFormatAndMipsDiffer_UsesActualLayout()
        {
            Assert.That(TextureSizeEstimator.EstimatePayloadBytes(
                4, 4, false, GraphicsFormat.R8G8B8A8_UNorm), Is.EqualTo(64L));
            Assert.That(TextureSizeEstimator.EstimatePayloadBytes(
                4, 4, true, GraphicsFormat.R8G8B8A8_UNorm), Is.EqualTo(84L));
            Assert.That(TextureSizeEstimator.EstimatePayloadBytes(
                4, 4, false, GraphicsFormat.RGBA_DXT1_UNorm), Is.EqualTo(8L));
            Assert.That(TextureSizeEstimator.EstimatePayloadBytes(
                4, 4, false, GraphicsFormat.RGBA_DXT5_UNorm), Is.EqualTo(16L));
            Assert.That(TextureSizeEstimator.EstimatePayloadBytes(
                4, 4, false, GraphicsFormat.None), Is.Zero);
        }

        [Test]
        public void Analyze_WhenTextureIsLargeAndUncompressed_RequiresReview()
        {
            var record = new OptimizationAssetSnapshot.AssetRecord(
                "Assets/Art/Large.png",
                "guid",
                OptimizationModels.AssetKind.Texture,
                1024L)
            {
                ImportedGraphicsFormat = GraphicsFormat.R8G8B8A8_UNorm,
                Width = 4096,
                Height = 4096,
                MaxTextureSize = 4096,
                TextureCompression =
                    TextureImporterCompression.Uncompressed
            };
            var findings =
                new List<OptimizationModels.OptimizationFinding>();
            OptimizationModels.OptimizationProfile profile =
                OptimizationDefaultProfiles.Create()[0];

            new TextureOptimizationAnalyzer().Analyze(
                record,
                profile,
                findings);

            Assert.That(findings.Count, Is.EqualTo(2));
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
                    OptimizationModels.ImporterProperty.TextureMaxSize));
            Assert.That(
                findings[1].Proposal.Property,
                Is.EqualTo(
                    OptimizationModels.ImporterProperty
                        .TextureCompression));
            Assert.That(findings[0].EstimatedSavingsBytes, Is.GreaterThan(0L));
        }

        [Test]
        public void Analyze_WhenCompressionQualityExceedsProfile_ProposesReview()
        {
            var record = new OptimizationAssetSnapshot.AssetRecord(
                "Assets/Art/Quality.png",
                "guid",
                OptimizationModels.AssetKind.Texture,
                1024L)
            {
                TextureCompression = TextureImporterCompression.Compressed,
                TextureCompressionQuality = 100
            };
            OptimizationModels.OptimizationProfile profile =
                OptimizationModels.OptimizationProfile.Create(
                    "quality",
                    "Quality",
                    2048,
                    70,
                    0.7f,
                    AudioClipLoadType.CompressedInMemory);
            var findings =
                new List<OptimizationModels.OptimizationFinding>();

            new TextureOptimizationAnalyzer().Analyze(record, profile, findings);

            Assert.That(findings, Has.Count.EqualTo(1));
            Assert.That(findings[0].Safety, Is.EqualTo(
                OptimizationModels.ChangeSafety.ReviewRequired));
            Assert.That(findings[0].Proposal.Property, Is.EqualTo(
                OptimizationModels.ImporterProperty.TextureCompressionQuality));
        }

        [Test]
        public void Analyze_WhenPlatformFormatDiffers_ProposesReview()
        {
            var record = new OptimizationAssetSnapshot.AssetRecord(
                "Assets/Art/Format.png",
                "guid",
                OptimizationModels.AssetKind.Texture,
                1024L)
            {
                SettingScope =
                    OptimizationModels.ImporterSettingScope.PlatformOverride,
                TextureCompression = TextureImporterCompression.Compressed,
                TextureFormat = TextureImporterFormat.RGB16
            };
            OptimizationModels.OptimizationProfile profile =
                OptimizationModels.OptimizationProfile.Create(
                    "format",
                    "Format",
                    2048,
                    70,
                    0.7f,
                    AudioClipLoadType.CompressedInMemory,
                    textureFormat: TextureImporterFormat.RGBA32);
            var findings =
                new List<OptimizationModels.OptimizationFinding>();

            new TextureOptimizationAnalyzer().Analyze(record, profile, findings);

            Assert.That(findings, Has.Count.EqualTo(1));
            Assert.That(findings[0].Safety, Is.EqualTo(
                OptimizationModels.ChangeSafety.ReviewRequired));
            Assert.That(findings[0].Proposal.Property, Is.EqualTo(
                OptimizationModels.ImporterProperty.TextureFormat));
        }
    }
}
