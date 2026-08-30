using System;
using System.Collections.Generic;
using System.IO;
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

        [Test]
        public void ApplyApprovedReviewChanges_WhenSelectionIsUnknown_Rejects()
        {
            var findings = new List<OptimizationModels.OptimizationFinding>
            {
                CreateFinding(
                    "texture.max-size",
                    OptimizationModels.ChangeSafety.ReviewRequired,
                    OptimizationModels.ImporterProperty.TextureMaxSize,
                    4096,
                    2048)
            };
            OptimizationModels.OptimizationPlan plan =
                new OptimizationPlanBuilder().Build(CreateAnalysis(findings));

            OptimizationModels.OptimizationApplyResult result =
                new OptimizationApplyService(
                    new OptimizationRestoreService())
                .ApplyApprovedReviewChanges(plan, new[] { "unknown" });

            Assert.That(result.Status, Is.EqualTo(
                OptimizationModels.OptimizationApplyStatus.RejectedStale));
            Assert.That(result.RestorePointPath, Is.Empty);
        }

        [Test]
        public void ApplyApprovedReviewChanges_WhenSafeChangeIsSelected_Rejects()
        {
            var findings = new List<OptimizationModels.OptimizationFinding>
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

            OptimizationModels.OptimizationApplyResult result =
                new OptimizationApplyService(
                    new OptimizationRestoreService())
                .ApplyApprovedReviewChanges(
                    plan,
                    new[] { plan.Changes[0].SelectionKey });

            Assert.That(result.Status, Is.EqualTo(
                OptimizationModels.OptimizationApplyStatus.RejectedStale));
            Assert.That(result.RestorePointPath, Is.Empty);
        }

        [Test]
        public void ApplyApprovedReviewChanges_WhenOverrideRateIsUnpaired_Rejects()
        {
            OptimizationModels.PlatformDescriptor platform = CreatePlatform();
            var setting = new OptimizationModels.OptimizationPlanChange(
                "Assets/Audio/Effect.wav",
                "audio-guid",
                "audio-state",
                OptimizationModels.AssetKind.Audio,
                "audio.sample-rate-setting",
                OptimizationModels.ChangeSafety.ReviewRequired,
                OptimizationModels.ImporterProperty.AudioSampleRateSetting,
                OptimizationModels.ImporterSettingScope.Default,
                OptimizationModels.OptimizationPropertyValue.FromInteger(
                    (int)AudioSampleRateSetting.PreserveSampleRate),
                OptimizationModels.OptimizationPropertyValue.FromInteger(
                    (int)AudioSampleRateSetting.OverrideSampleRate),
                "Test sample-rate policy.");
            var overrideRate = new OptimizationModels.OptimizationPlanChange(
                "Assets/Audio/Effect.wav",
                "audio-guid",
                "audio-state",
                OptimizationModels.AssetKind.Audio,
                "audio.sample-rate-override",
                OptimizationModels.ChangeSafety.ReviewRequired,
                OptimizationModels.ImporterProperty.AudioSampleRateOverride,
                OptimizationModels.ImporterSettingScope.Default,
                OptimizationModels.OptimizationPropertyValue.FromInteger(0),
                OptimizationModels.OptimizationPropertyValue.FromInteger(22050),
                "Test sample-rate override.");
            var plan = new OptimizationModels.OptimizationPlan(
                "config-guid",
                "config-fingerprint",
                platform,
                DateTime.UtcNow,
                new[] { setting, overrideRate });

            OptimizationModels.OptimizationApplyResult result =
                new OptimizationApplyService(
                    new OptimizationRestoreService())
                .ApplyApprovedReviewChanges(
                    plan,
                    new[] { setting.SelectionKey });

            Assert.That(result.Status, Is.EqualTo(
                OptimizationModels.OptimizationApplyStatus.RejectedStale));
            Assert.That(result.Message, Does.Contain("both"));
            Assert.That(result.RestorePointPath, Is.Empty);
        }

        [Test]
        public void RestorePoint_WithInconsistentPlatformTuple_IsRejected()
        {
            var restorePoint = new OptimizationImporterGateway.RestorePointState
            {
                schemaVersion = OptimizationImporterGateway
                    .RestorePointSchemaVersion,
                transactionId = "restore-point-id",
                createdAtUtc = DateTime.UtcNow.ToString("O"),
                configGuid = "config-guid",
                configFingerprint = "config-fingerprint",
                platform = new OptimizationImporterGateway.PlatformState
                {
                    buildTarget = (int)BuildTarget.Android,
                    buildTargetGroup = (int)BuildTargetGroup.Standalone,
                    importerPlatformName = "Standalone"
                },
                assets = new List<OptimizationImporterGateway.AssetState>
                {
                    new OptimizationImporterGateway.AssetState
                    {
                        assetGuid = "asset-guid",
                        assetPath = "Assets/Art/Large.png",
                        assetKind = (int)OptimizationModels.AssetKind.Texture,
                        preApplyFingerprint = "asset-state",
                        properties = new List<
                            OptimizationImporterGateway.PropertyState>
                        {
                            new OptimizationImporterGateway.PropertyState
                            {
                                property = (int)OptimizationModels
                                    .ImporterProperty.TextureMaxSize,
                                scope = (int)OptimizationModels
                                    .ImporterSettingScope.Default,
                                beforeValue = OptimizationImporterGateway
                                    .ValueState.FromModel(
                                        OptimizationModels
                                            .OptimizationPropertyValue
                                            .FromInteger(1024)),
                                afterValue = OptimizationImporterGateway
                                    .ValueState.FromModel(
                                        OptimizationModels
                                            .OptimizationPropertyValue
                                            .FromInteger(512))
                            }
                        }
                    }
                }
            };
            string path = Path.Combine(
                Path.GetTempPath(),
                "unity-architect-invalid-restore-point-" +
                Guid.NewGuid().ToString("N") + ".json");

            try
            {
                File.WriteAllText(
                    path,
                    UnityEngine.JsonUtility.ToJson(restorePoint, false));

                Assert.That(
                    new OptimizationImporterGateway().TryReadRestorePoint(
                        path,
                        out OptimizationImporterGateway.RestorePointState
                            ignored,
                        out string error),
                    Is.False);
                Assert.That(error, Does.Contain("platform tuple"));
            }
            finally
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }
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
            OptimizationModels.PlatformDescriptor platform = CreatePlatform();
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

        private static OptimizationModels.PlatformDescriptor CreatePlatform()
        {
            return new OptimizationModels.PlatformDescriptor(
                "Android",
                "Android",
                BuildTarget.Android,
                BuildTargetGroup.Android,
                "Android",
                true,
                true);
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
