using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Optimization.Editor.Tests
{
    public sealed class OptimizationRuleResolverTests
    {
        [Test]
        public void Resolve_WhenSpecificRuleExists_UsesSpecificProfile()
        {
            OptimizationProjectConfig config = CreateConfig();
            try
            {
                AddRule(
                    config,
                    "Assets/Game/Art",
                    OptimizationModels.AssetKind.Texture,
                    OptimizationDefaultProfiles.SizeFocusedId,
                    false);
                var resolver = new OptimizationRuleResolver();

                OptimizationModels.OptimizationProfile profile =
                    resolver.Resolve(
                        config,
                        "Assets/Game/Art/Hero.png",
                        OptimizationModels.AssetKind.Texture);

                Assert.That(profile.Id, Is.EqualTo(
                    OptimizationDefaultProfiles.SizeFocusedId));
            }
            finally
            {
                Object.DestroyImmediate(config);
            }
        }

        [Test]
        public void Resolve_WhenSpecificExclusionExists_ReturnsNull()
        {
            OptimizationProjectConfig config = CreateConfig();
            try
            {
                AddRule(
                    config,
                    "Assets/Game/Art/Heroes",
                    OptimizationModels.AssetKind.Texture,
                    OptimizationDefaultProfiles.BalancedId,
                    true);
                var resolver = new OptimizationRuleResolver();

                OptimizationModels.OptimizationProfile profile =
                    resolver.Resolve(
                        config,
                        "Assets/Game/Art/Heroes/Main.png",
                        OptimizationModels.AssetKind.Texture);

                Assert.That(profile, Is.Null);
            }
            finally
            {
                Object.DestroyImmediate(config);
            }
        }

        [Test]
        public void Resolve_WhenPathOnlySharesPrefix_UsesDefaultProfile()
        {
            OptimizationProjectConfig config = CreateConfig();
            try
            {
                AddRule(
                    config,
                    "Assets/UI",
                    OptimizationModels.AssetKind.Texture,
                    OptimizationDefaultProfiles.SizeFocusedId,
                    false);
                var resolver = new OptimizationRuleResolver();

                OptimizationModels.OptimizationProfile profile =
                    resolver.Resolve(
                        config,
                        "Assets/UI2/Icon.png",
                        OptimizationModels.AssetKind.Texture);

                Assert.That(profile.Id, Is.EqualTo(
                    OptimizationDefaultProfiles.BalancedId));
            }
            finally
            {
                Object.DestroyImmediate(config);
            }
        }

        [Test]
        public void Resolve_WhenParentExcluded_KeepsMoreSpecificAssetExcluded()
        {
            OptimizationProjectConfig config = CreateConfig();
            try
            {
                AddRule(config, "Assets/Art", OptimizationModels.AssetKind.Texture,
                    OptimizationDefaultProfiles.BalancedId, true);
                AddRule(config, "Assets/Art/Hero", OptimizationModels.AssetKind.Texture,
                    OptimizationDefaultProfiles.SizeFocusedId, false);
                Assert.That(new OptimizationRuleResolver().Resolve(config,
                    "Assets/Art/Hero/Icon.png", OptimizationModels.AssetKind.Texture, out string reason), Is.Null);
                Assert.That(reason, Does.Contain("Excluded"));
            }
            finally
            {
                Object.DestroyImmediate(config);
            }
        }

        private static OptimizationProjectConfig CreateConfig()
        {
            OptimizationProjectConfig config =
                ScriptableObject.CreateInstance<OptimizationProjectConfig>();
            config.EnsureDefaults();
            return config;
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
