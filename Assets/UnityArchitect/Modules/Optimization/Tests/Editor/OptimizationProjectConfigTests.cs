using NUnit.Framework;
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
            }
            finally
            {
                Object.DestroyImmediate(config);
            }
        }
    }
}
