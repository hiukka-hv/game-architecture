using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Optimization.Editor.Tests
{
    public sealed class OptimizationApplyRestoreTests
    {
        [Test]
        public void Build_WhenAssetHasMultipleTextureFindings_DeduplicatesChange()
        {
            OptimizationProjectConfig config =
                ScriptableObject.CreateInstance<OptimizationProjectConfig>();
            try
            {
                config.EnsureDefaults();
                var findings =
                    new List<OptimizationModels.OptimizationFinding>
                    {
                        CreateFinding("texture.max-size"),
                        CreateFinding("texture.compression")
                    };
                var builder = new OptimizationPlanBuilder(
                    new OptimizationRuleResolver());

                IReadOnlyList<OptimizationModels.OptimizationChange> changes =
                    builder.Build(config, findings);

                Assert.That(changes.Count, Is.EqualTo(1));
                Assert.That(
                    changes[0].Kind,
                    Is.EqualTo(
                        OptimizationModels.ChangeKind.TextureSettings));
                Assert.That(
                    changes[0].Safety,
                    Is.EqualTo(OptimizationModels.ChangeSafety.Safe));
            }
            finally
            {
                Object.DestroyImmediate(config);
            }
        }

        private static OptimizationModels.OptimizationFinding CreateFinding(
            string ruleId)
        {
            return new OptimizationModels.OptimizationFinding(
                ruleId,
                "Assets/Art/Large.png",
                OptimizationModels.AssetKind.Texture,
                OptimizationModels.FindingSeverity.Warning,
                OptimizationModels.ChangeSafety.Safe,
                OptimizationModels.EvidenceKind.Estimated,
                ruleId,
                "Test finding",
                100L,
                50L);
        }
    }
}
