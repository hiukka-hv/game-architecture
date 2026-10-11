using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Optimization.Editor.Tests
{
    public sealed class OptimizationProjectConfigTests
    {
        [TestCase("textureCompression", OptimizationModels.ManagedImportFields.TextureCompression)]
        [TestCase("audioCompressionFormat", OptimizationModels.ManagedImportFields.AudioCompressionFormat)]
        [TestCase("audioSampleRateSetting", OptimizationModels.ManagedImportFields.AudioSampleRate)]
        [TestCase("audioLoadType", OptimizationModels.ManagedImportFields.AudioLoadType)]
        public void Validation_OnlyRejectsInvalidEnumsWhenManaged(
            string field, OptimizationModels.ManagedImportFields managed)
        {
            var config = ScriptableObject.CreateInstance<OptimizationProjectConfig>();
            try
            {
                config.EnsureDefaults();
                var serialized = new SerializedObject(config);
                var profile = serialized.FindProperty("profiles").GetArrayElementAtIndex(0);
                profile.FindPropertyRelative(field).intValue = int.MaxValue;
                profile.FindPropertyRelative("textureFormat").intValue = int.MaxValue;
                profile.FindPropertyRelative("streamingThresholdSeconds").floatValue = -1f;
                profile.FindPropertyRelative("managedFields").intValue = 0;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                Assert.That(config.TryValidate(out string error), Is.True, error);
                serialized.Update();
                profile.FindPropertyRelative("managedFields").intValue = (int)managed;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                Assert.That(config.TryValidate(out error), Is.False);
                Assert.That(error, Does.Contain("managed field"));
            }
            finally
            {
                Object.DestroyImmediate(config);
            }
        }

        [Test]
        public void EnsureDefaults_WhenConfigIsNew_CreatesBuiltInProfiles()
        {
            OptimizationProjectConfig config =
                ScriptableObject.CreateInstance<OptimizationProjectConfig>();

            try
            {
                config.EnsureDefaults();

                Assert.That(config.ApplyRulesOnImport, Is.False);
                Assert.That(config.Profiles.Count, Is.EqualTo(3));
                Assert.That(
                    config.FindProfile(OptimizationDefaultProfiles.BalancedId),
                    Is.Not.Null);
                Assert.That(
                    config.FindProfile(
                        OptimizationDefaultProfiles.SizeFocusedId),
                    Is.Not.Null);
                Assert.That(
                    config.FindProfile(
                        OptimizationDefaultProfiles.VisualQualityId),
                    Is.Not.Null);
                for (int index = 0; index < config.Profiles.Count; index++)
                {
                    Assert.That(
                        config.Profiles[index].TryValidate(out string error),
                        Is.True,
                        error);
                }
                Assert.That(config.TryValidate(out string configError),
                    Is.True,
                    configError);
            }
            finally
            {
                Object.DestroyImmediate(config);
            }
        }

        [Test]
        public void CalculateFingerprint_WhenDefaultsAreEnsured_IsStable()
        {
            OptimizationProjectConfig config =
                ScriptableObject.CreateInstance<OptimizationProjectConfig>();

            try
            {
                config.EnsureDefaults();
                string firstJson = EditorJsonUtility.ToJson(config);
                string firstFingerprint = config.CalculateFingerprint();

                config.EnsureDefaults();

                Assert.That(EditorJsonUtility.ToJson(config),
                    Is.EqualTo(firstJson));
                Assert.That(config.CalculateFingerprint(),
                    Is.EqualTo(firstFingerprint));
            }
            finally
            {
                Object.DestroyImmediate(config);
            }
        }

        [Test]
        public void Profile_WhenTextureMaxSizeIsInvalid_FailsValidation()
        {
            OptimizationModels.OptimizationProfile profile =
                OptimizationModels.OptimizationProfile.Create(
                    "invalid",
                    "Invalid",
                    1000,
                    70,
                    0.7f,
                    AudioClipLoadType.CompressedInMemory);

            Assert.That(profile.TryValidate(out string error), Is.False);
            Assert.That(error, Does.Contain("power of two"));
        }

        [Test]
        public void TryValidate_WhenRuleReferencesUnknownProfile_Fails()
        {
            OptimizationProjectConfig config =
                ScriptableObject.CreateInstance<OptimizationProjectConfig>();
            try
            {
                config.EnsureDefaults();
                AddRule(
                    config,
                    "Assets/UI",
                    OptimizationModels.AssetKind.Texture,
                    "missing-profile",
                    false);

                Assert.That(config.TryValidate(out string error), Is.False);
                Assert.That(error, Does.Contain("does not exist"));
            }
            finally
            {
                Object.DestroyImmediate(config);
            }
        }

        [Test]
        public void TryValidate_WhenRulePathHasEmptySegment_Fails()
        {
            OptimizationProjectConfig config =
                ScriptableObject.CreateInstance<OptimizationProjectConfig>();
            try
            {
                config.EnsureDefaults();
                AddRule(
                    config,
                    "Assets/UI//Menu",
                    OptimizationModels.AssetKind.Texture,
                    OptimizationDefaultProfiles.BalancedId,
                    false);

                Assert.That(config.TryValidate(out string error), Is.False);
                Assert.That(error, Does.Contain("invalid path segment"));
            }
            finally
            {
                Object.DestroyImmediate(config);
            }
        }

        [Test]
        public void TryValidate_WhenBudgetIdsDifferOnlyByCase_Fails()
        {
            OptimizationProjectConfig config =
                ScriptableObject.CreateInstance<OptimizationProjectConfig>();
            try
            {
                config.EnsureDefaults();
                AddBudget(config, "ExampleTarget", 10f, 0f, 0f, 0f);
                AddBudget(config, "exampletarget", 20f, 0f, 0f, 0f);

                Assert.That(config.TryValidate(out string error), Is.False);
                Assert.That(error, Does.Contain("duplicated"));
            }
            finally
            {
                Object.DestroyImmediate(config);
            }
        }

        [Test]
        public void TryValidate_WhenBudgetValueIsNegative_Fails()
        {
            OptimizationProjectConfig config =
                ScriptableObject.CreateInstance<OptimizationProjectConfig>();
            try
            {
                config.EnsureDefaults();
                AddBudget(config, "*", -1f, 0f, 0f, 0f);

                Assert.That(config.TryValidate(out string error), Is.False);
                Assert.That(error, Does.Contain("non-negative"));
            }
            finally
            {
                Object.DestroyImmediate(config);
            }
        }

        [Test]
        public void ResolveSizeBudget_ExactZeroBudgetOverridesWildcard()
        {
            OptimizationProjectConfig config =
                ScriptableObject.CreateInstance<OptimizationProjectConfig>();
            try
            {
                config.EnsureDefaults();
                AddBudget(config, "*", 50f, 10f, 10f, 5f);
                AddBudget(config, "ExampleTarget", 0f, 0f, 0f, 0f);
                var platform = new OptimizationModels.PlatformDescriptor(
                    "ExampleTarget",
                    "Example Target",
                    BuildTarget.StandaloneWindows64,
                    BuildTargetGroup.Standalone,
                    "Standalone",
                    true,
                    true);

                Assert.That(
                    config.TryResolveSizeBudget(
                        platform,
                        out OptimizationSizeSnapshot.Budget budget),
                    Is.True);
                Assert.That(budget.IsExactMatch, Is.True);
                Assert.That(budget.ConfiguredPlatformId,
                    Is.EqualTo("ExampleTarget"));
                Assert.That(budget.IsEnabled, Is.False);
            }
            finally
            {
                Object.DestroyImmediate(config);
            }
        }

        [Test]
        public void ResolveSizeBudget_WhenExactIsMissing_UsesWildcard()
        {
            OptimizationProjectConfig config =
                ScriptableObject.CreateInstance<OptimizationProjectConfig>();
            try
            {
                config.EnsureDefaults();
                AddBudget(config, "*", 12.5f, 0f, 0f, 0f);
                var platform = new OptimizationModels.PlatformDescriptor(
                    "FutureTarget",
                    "Future Target",
                    BuildTarget.StandaloneWindows64,
                    BuildTargetGroup.Standalone,
                    "Standalone",
                    true,
                    true);

                Assert.That(
                    config.TryResolveSizeBudget(
                        platform,
                        out OptimizationSizeSnapshot.Budget budget),
                    Is.True);
                Assert.That(budget.IsExactMatch, Is.False);
                Assert.That(budget.TotalBuildBytes,
                    Is.EqualTo(13107200L));
            }
            finally
            {
                Object.DestroyImmediate(config);
            }
        }

        private static void AddRule(
            OptimizationProjectConfig config,
            string pathPrefix,
            OptimizationModels.AssetKind assetKind,
            string profileId,
            bool isExcluded)
        {
            var serialized = new SerializedObject(config);
            SerializedProperty rules = serialized.FindProperty("pathRules");
            int index = rules.arraySize;
            rules.InsertArrayElementAtIndex(index);
            SerializedProperty rule = rules.GetArrayElementAtIndex(index);
            rule.FindPropertyRelative("pathPrefix").stringValue = pathPrefix;
            rule.FindPropertyRelative("assetKind").enumValueIndex =
                (int)assetKind;
            rule.FindPropertyRelative("profileId").stringValue = profileId;
            rule.FindPropertyRelative("isExcluded").boolValue = isExcluded;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void AddBudget(
            OptimizationProjectConfig config,
            string platformId,
            float totalBuildMegabytes,
            float textureTotalMegabytes,
            float audioTotalMegabytes,
            float singleAssetMegabytes)
        {
            var serialized = new SerializedObject(config);
            SerializedProperty budgets = serialized.FindProperty("sizeBudgets");
            int index = budgets.arraySize;
            budgets.InsertArrayElementAtIndex(index);
            SerializedProperty budget = budgets.GetArrayElementAtIndex(index);
            budget.FindPropertyRelative("platformId").stringValue = platformId;
            budget.FindPropertyRelative("totalBuildMegabytes").floatValue =
                totalBuildMegabytes;
            budget.FindPropertyRelative("textureTotalMegabytes").floatValue =
                textureTotalMegabytes;
            budget.FindPropertyRelative("audioTotalMegabytes").floatValue =
                audioTotalMegabytes;
            budget.FindPropertyRelative("singleAssetMegabytes").floatValue =
                singleAssetMegabytes;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
