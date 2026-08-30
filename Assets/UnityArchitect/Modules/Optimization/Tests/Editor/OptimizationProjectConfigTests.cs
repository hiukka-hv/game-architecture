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
    }
}
