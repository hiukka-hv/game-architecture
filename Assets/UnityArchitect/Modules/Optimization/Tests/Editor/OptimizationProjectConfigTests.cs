using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Optimization.Editor.Tests
{
    public sealed class OptimizationProjectConfigTests
    {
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
    }
}
