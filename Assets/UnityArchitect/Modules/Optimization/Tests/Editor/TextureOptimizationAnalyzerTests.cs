using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;

namespace UnityArchitect.Platforms.Unity.Optimization.Editor.Tests
{
    public sealed class TextureOptimizationAnalyzerTests
    {
        [Test]
        public void Analyze_WhenTextureIsLargeAndUncompressed_RequiresReview()
        {
            var record = new OptimizationAssetSnapshot.AssetRecord(
                "Assets/Art/Large.png",
                "guid",
                OptimizationModels.AssetKind.Texture,
                1024L)
            {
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
    }
}
