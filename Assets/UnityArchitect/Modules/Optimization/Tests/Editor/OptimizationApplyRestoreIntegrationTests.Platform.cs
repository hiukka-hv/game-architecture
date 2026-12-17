using System.Linq;
using NUnit.Framework;
using UnityEditor;

namespace UnityArchitect.Platforms.Unity.Optimization.Editor.Tests
{
    public sealed partial class OptimizationApplyRestoreIntegrationTests
    {
        private const string Android = "Android";

        [Test]
        public void ApplyApproved_WhenNamedOverrideIsMissing_CreatesItAndRestoreRemovesIt()
        {
            OptimizationProjectConfig config = CreateActiveConfig();
            string path = _testRoot + "/Named.png";
            CreateTextureAsset(path, true);
            TextureImporterPlatformSettings before = GetImporter(path).GetPlatformTextureSettings(Android);
            Assert.That(before.overridden, Is.False);

            OptimizationModels.OptimizationPlanChange[] changes =
            {
                CreateNamedChange(path, OptimizationModels.ImporterProperty.TextureOverrideEnabled,
                    OptimizationModels.OptimizationPropertyValue.FromBoolean(false),
                    OptimizationModels.OptimizationPropertyValue.FromBoolean(true)),
                CreateNamedChange(path, OptimizationModels.ImporterProperty.TextureMaxSize,
                    OptimizationModels.OptimizationPropertyValue.FromInteger(before.maxTextureSize),
                    OptimizationModels.OptimizationPropertyValue.FromInteger(GetDifferentMaxSize(before.maxTextureSize))),
                CreateNamedChange(path, OptimizationModels.ImporterProperty.TextureFormat,
                    OptimizationModels.OptimizationPropertyValue.FromInteger((int)before.format),
                    OptimizationModels.OptimizationPropertyValue.FromInteger((int)TextureImporterFormat.ASTC_6x6))
            };
            var restore = new OptimizationRestoreService();
            OptimizationModels.OptimizationApplyResult result = new OptimizationApplyService(restore)
                .ApplyApprovedReviewChanges(CreatePlan(config, changes), changes.Select(change => change.SelectionKey).ToList());
            TrackRestorePoint(result.RestorePointPath);

            Assert.That(result.Status, Is.EqualTo(OptimizationModels.OptimizationApplyStatus.Succeeded), result.Message);
            TextureImporterPlatformSettings applied = GetImporter(path).GetPlatformTextureSettings(Android);
            Assert.That(applied.overridden, Is.True);
            Assert.That(applied.format, Is.EqualTo(TextureImporterFormat.ASTC_6x6));
            Assert.That(applied.maxTextureSize, Is.EqualTo(GetDifferentMaxSize(before.maxTextureSize)));

            result = restore.RestoreResult(result.RestorePointPath);
            Assert.That(result.Status, Is.EqualTo(OptimizationModels.OptimizationApplyStatus.Succeeded), result.Message);
            Assert.That(GetImporter(path).GetPlatformTextureSettings(Android).overridden, Is.False);
        }

        [Test]
        public void ImportPolicy_WhenProfileManagesOverrides_WritesEveryPlatformAndEvaluatesClean()
        {
            string path = _testRoot + "/Policy.png";
            CreateTextureAsset(path, true);
            OptimizationModels.OptimizationProfile profile = OptimizationDefaultProfiles.Create()
                .Find(candidate => candidate.Id == OptimizationDefaultProfiles.SizeFocusedId);
            TextureImporter importer = GetImporter(path);

            OptimizationImportPolicy.Apply(importer, profile);
            importer.SaveAndReimport();

            importer = GetImporter(path);
            // The 4 px test texture matches the small-texture rule on both platforms.
            Assert.That(importer.GetPlatformTextureSettings(Android).format, Is.EqualTo(TextureImporterFormat.ASTC_4x4));
            Assert.That(importer.GetPlatformTextureSettings("iPhone").format, Is.EqualTo(TextureImporterFormat.ASTC_4x4));
            Assert.That(importer.GetPlatformTextureSettings("iPhone").overridden, Is.True);
            var record = new OptimizationAssetSnapshot.AssetRecord(
                path, AssetDatabase.AssetPathToGUID(path), OptimizationModels.AssetKind.Texture, 0L);
            OptimizationImportPolicy.CaptureNamedOverrides(record, importer);
            Assert.That(OptimizationImportPolicy.Evaluate(record, profile)
                .Where(finding => finding.Proposal.Scope ==
                                  OptimizationModels.ImporterSettingScope.NamedPlatformOverride), Is.Empty);
        }

        [Test]
        public void ImportPolicy_WhenOverrideIsMissing_ProposesNamedPlatformChanges()
        {
            string path = _testRoot + "/Evaluate.png";
            CreateTextureAsset(path, true);
            OptimizationModels.OptimizationProfile profile = OptimizationDefaultProfiles.Create()[0];
            var record = new OptimizationAssetSnapshot.AssetRecord(
                path, AssetDatabase.AssetPathToGUID(path), OptimizationModels.AssetKind.Texture, 0L);
            OptimizationImportPolicy.CaptureNamedOverrides(record, GetImporter(path));

            var named = OptimizationImportPolicy.Evaluate(record, profile)
                .Where(finding => finding.Proposal.Scope ==
                                  OptimizationModels.ImporterSettingScope.NamedPlatformOverride)
                .ToList();

            Assert.That(named.Any(finding => finding.Proposal.PlatformName == Android &&
                                             finding.Proposal.Property ==
                                             OptimizationModels.ImporterProperty.TextureOverrideEnabled), Is.True);
            Assert.That(named.Any(finding => finding.Proposal.PlatformName == "iPhone"), Is.True);
        }

        [Test]
        public void SkipLabel_WhenAssetHasLabel_IsSkipped()
        {
            string path = _testRoot + "/Skip.png";
            CreateTextureAsset(path, true);
            Assert.That(OptimizationAssetLabels.IsSkipped(path), Is.False);

            AssetDatabase.SetLabels(AssetDatabase.LoadMainAssetAtPath(path), new[] { OptimizationAssetLabels.SkipLabel });

            Assert.That(OptimizationAssetLabels.IsSkipped(path), Is.True);
        }

        [Test]
        public void ProfileLabel_WhenAssetHasLabel_WinsOverDefaultProfile()
        {
            OptimizationProjectConfig config = CreateActiveConfig();
            string path = _testRoot + "/Labelled.png";
            CreateTextureAsset(path, true);
            AssetDatabase.SetLabels(AssetDatabase.LoadMainAssetAtPath(path),
                new[] { OptimizationAssetLabels.ProfilePrefix + OptimizationDefaultProfiles.VisualQualityId });

            OptimizationModels.OptimizationProfile profile = new OptimizationRuleResolver().Resolve(
                config, path, OptimizationModels.AssetKind.Texture, out string reason);

            Assert.That(profile.Id, Is.EqualTo(OptimizationDefaultProfiles.VisualQualityId));
            StringAssert.StartsWith("Label:", reason);
        }

        [Test]
        public void PrepareActiveConfig_WhenProjectHasOneInactiveConfig_ActivatesUpgradesAndSaves()
        {
            var config = UnityEngine.ScriptableObject.CreateInstance<OptimizationProjectConfig>();
            AssetDatabase.CreateAsset(config, _configPath);
            var serialized = new SerializedObject(config);
            serialized.FindProperty("importPolicyVersion").intValue = 1;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
            if (OptimizationProjectConfig.FindProjectConfigs().Count != 1)
            {
                Assert.Ignore("The project holds other optimization configs.");
            }

            OptimizationProjectConfig.PrepareActiveConfig();

            Assert.That(OptimizationProjectConfig.TryGetActive(out OptimizationProjectConfig active), Is.True);
            Assert.That(active, Is.SameAs(config));
            Assert.That(EditorUtility.IsDirty(config), Is.False);
            Assert.That(new SerializedObject(config).FindProperty("importPolicyVersion").intValue, Is.EqualTo(4));
        }

        [Test]
        public void SaveUpgrade_WhenUpgradeLostItsDirtyFlag_WritesTheUpgradedConfig()
        {
            var config = UnityEngine.ScriptableObject.CreateInstance<OptimizationProjectConfig>();
            AssetDatabase.CreateAsset(config, _configPath);
            var serialized = new SerializedObject(config);
            serialized.FindProperty("importPolicyVersion").intValue = 3;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();

            config.EnsureDefaults();
            EditorUtility.ClearDirty(config);
            config.SaveUpgrade();

            Assert.That(System.IO.File.ReadAllText(_configPath), Does.Contain("importPolicyVersion: 4"));
        }

        private static TextureImporter GetImporter(string path)
        {
            return (TextureImporter)AssetImporter.GetAtPath(path);
        }

        private static OptimizationModels.OptimizationPlanChange CreateNamedChange(
            string path,
            OptimizationModels.ImporterProperty property,
            OptimizationModels.OptimizationPropertyValue expected,
            OptimizationModels.OptimizationPropertyValue desired)
        {
            Assert.That(new OptimizationImporterGateway().TryGetAssetFingerprint(
                path, out string fingerprint, out string error), Is.True, error);
            return new OptimizationModels.OptimizationPlanChange(
                path, AssetDatabase.AssetPathToGUID(path), fingerprint,
                OptimizationModels.AssetKind.Texture, "import.policy.named",
                OptimizationModels.ChangeSafety.ReviewRequired,
                property,
                OptimizationModels.ImporterSettingScope.NamedPlatformOverride,
                expected, desired, "Named platform override.", Android);
        }
    }
}
