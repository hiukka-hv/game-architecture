using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;

namespace UnityArchitect.Platforms.Unity.Optimization.Editor.Tests
{
    public sealed class OptimizationApplyRestoreTests
    {
        [Test]
        public void Build_WhenTwoFieldsAreProposed_CreatesTwoExactChanges()
        {
            var findings = new List<OptimizationModels.OptimizationFinding>
            {
                CreateFinding(
                    "texture.max-size",
                    OptimizationModels.ChangeSafety.ReviewRequired,
                    OptimizationModels.ImporterProperty.TextureMaxSize,
                    4096,
                    2048),
                CreateFinding(
                    "texture.compression",
                    OptimizationModels.ChangeSafety.ReviewRequired,
                    OptimizationModels.ImporterProperty.TextureCompression,
                    (int)TextureImporterCompression.Uncompressed,
                    (int)TextureImporterCompression.Compressed)
            };

            OptimizationModels.OptimizationPlan plan =
                new OptimizationPlanBuilder().Build(CreateAnalysis(findings));

            Assert.That(plan.Changes.Count, Is.EqualTo(2));
            Assert.That(
                plan.Changes[0].Property,
                Is.EqualTo(
                    OptimizationModels.ImporterProperty.TextureMaxSize));
            Assert.That(
                plan.Changes[1].Property,
                Is.EqualTo(
                    OptimizationModels.ImporterProperty
                        .TextureCompression));
        }

        [Test]
        public void Build_WhenSameFieldHasMixedSafety_UsesStrictestSafety()
        {
            var findings = new List<OptimizationModels.OptimizationFinding>
            {
                CreateFinding(
                    "texture.max-size.safe",
                    OptimizationModels.ChangeSafety.Safe,
                    OptimizationModels.ImporterProperty.TextureMaxSize,
                    4096,
                    2048),
                CreateFinding(
                    "texture.max-size.review",
                    OptimizationModels.ChangeSafety.ReviewRequired,
                    OptimizationModels.ImporterProperty.TextureMaxSize,
                    4096,
                    2048)
            };

            OptimizationModels.OptimizationPlan plan =
                new OptimizationPlanBuilder().Build(CreateAnalysis(findings));

            Assert.That(plan.Changes.Count, Is.EqualTo(1));
            Assert.That(
                plan.Changes[0].Safety,
                Is.EqualTo(
                    OptimizationModels.ChangeSafety.ReviewRequired));

            findings.Reverse();
            plan = new OptimizationPlanBuilder().Build(
                CreateAnalysis(findings));
            Assert.That(
                plan.Changes[0].Safety,
                Is.EqualTo(
                    OptimizationModels.ChangeSafety.ReviewRequired));
        }

        [Test]
        public void Build_WhenFindingHasNoProposal_SkipsFinding()
        {
            var findings = new List<OptimizationModels.OptimizationFinding>
            {
                new OptimizationModels.OptimizationFinding(
                    "unknown.rule",
                    "Assets/Art/Large.png",
                    OptimizationModels.AssetKind.Texture,
                    OptimizationModels.FindingSeverity.Warning,
                    OptimizationModels.ChangeSafety.Safe,
                    OptimizationModels.EvidenceKind.Estimated,
                    "Unknown",
                    "No exact change proposal.",
                    100L,
                    50L)
            };

            OptimizationModels.OptimizationPlan plan =
                new OptimizationPlanBuilder().Build(CreateAnalysis(findings));

            Assert.That(plan.Changes, Is.Empty);
        }

        [Test]
        public void Build_WhenPlanIsCreated_ExposesReadOnlyChanges()
        {
            var findings = new List<
                OptimizationModels.OptimizationFinding>
            {
                CreateFinding(
                    "texture.max-size",
                    OptimizationModels.ChangeSafety.Safe,
                    OptimizationModels.ImporterProperty.TextureMaxSize,
                    4096,
                    2048)
            };
            OptimizationModels.OptimizationPlan plan =
                new OptimizationPlanBuilder().Build(CreateAnalysis(findings));
            var collection = plan.Changes as ICollection<
                OptimizationModels.OptimizationPlanChange>;

            Assert.That(collection, Is.Not.Null);
            Assert.That(collection.IsReadOnly, Is.True);
            Assert.Throws<NotSupportedException>(
                () => collection.Add(plan.Changes[0]));
        }

        private static OptimizationModels.AnalysisResult CreateAnalysis(
            List<OptimizationModels.OptimizationFinding> findings)
        {
            var record = new OptimizationAssetSnapshot.AssetRecord(
                "Assets/Art/Large.png",
                "asset-guid",
                OptimizationModels.AssetKind.Texture,
                1024L)
            {
                StateFingerprint = "asset-state",
                SettingScope =
                    OptimizationModels.ImporterSettingScope.Default
            };
            var platform = new OptimizationModels.PlatformDescriptor(
                "Android",
                "Android",
                BuildTarget.Android,
                BuildTargetGroup.Android,
                "Android",
                true,
                true);
            var snapshot = new OptimizationAssetSnapshot(
                DateTime.UtcNow,
                "test",
                platform,
                new List<OptimizationAssetSnapshot.AssetRecord> { record });
            return new OptimizationModels.AnalysisResult(
                snapshot,
                findings,
                "config-guid",
                "config-fingerprint");
        }

        private static OptimizationModels.OptimizationFinding CreateFinding(
            string ruleId,
            OptimizationModels.ChangeSafety safety,
            OptimizationModels.ImporterProperty property,
            int expected,
            int desired)
        {
            return new OptimizationModels.OptimizationFinding(
                ruleId,
                "Assets/Art/Large.png",
                OptimizationModels.AssetKind.Texture,
                OptimizationModels.FindingSeverity.Warning,
                safety,
                OptimizationModels.EvidenceKind.Estimated,
                ruleId,
                "Test finding",
                100L,
                50L,
                new OptimizationModels.OptimizationChangeProposal(
                    property,
                    OptimizationModels.ImporterSettingScope.Default,
                    OptimizationModels.OptimizationPropertyValue.FromInteger(
                        expected),
                    OptimizationModels.OptimizationPropertyValue.FromInteger(
                        desired)));
        }
    }
}
