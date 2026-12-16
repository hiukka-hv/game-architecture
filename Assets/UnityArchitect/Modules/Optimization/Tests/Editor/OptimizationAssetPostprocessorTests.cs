using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Optimization.Editor.Tests
{
    public sealed class OptimizationAssetPostprocessorTests
    {
        [TestCase(false, OptimizationModels.ImportAutomationMode.Disabled)]
        [TestCase(true, OptimizationModels.ImportAutomationMode.EnforcePolicy)]
        public void Config_WhenLegacyBooleanLoaded_MigratesWithoutChangingIntent(
            bool enabled, OptimizationModels.ImportAutomationMode expected)
        {
            OptimizationProjectConfig config = ScriptableObject.CreateInstance<OptimizationProjectConfig>();
            try
            {
                SerializedObject serialized = new SerializedObject(config);
                serialized.FindProperty("importPolicyVersion").intValue = 0;
                serialized.FindProperty("importAutomationEnabled").boolValue = enabled;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                config.EnsureDefaults();
                Assert.That(config.ImportMode, Is.EqualTo(expected));
                config.EnsureDefaults();
                Assert.That(config.ImportMode, Is.EqualTo(expected));
            }
            finally
            {
                Object.DestroyImmediate(config);
            }
        }

        [Test]
        public void GetVersion_WhenCreated_IsPositive()
        {
            var processor = new OptimizationAssetPostprocessor();

            Assert.That(processor.GetVersion(), Is.EqualTo(6u));
        }

        [TestCase("Assets/Art/Hero.png", true)]
        [TestCase("Packages/com.example/Texture.png", false)]
        [TestCase("", false)]
        public void CanProcessPath_WhenCalled_RestrictsToProjectAssets(
            string path,
            bool expected)
        {
            Assert.That(
                OptimizationAssetPostprocessor.CanProcessPath(path),
                Is.EqualTo(expected));
        }

        [Test]
        public void Suppress_WithAssetPaths_DoesNotSuppressOtherAssets()
        {
            string target = "Assets/__OptimizerSuppressionTarget.png";
            string other = "Assets/__OptimizerSuppressionOther.png";

            using (OptimizationAssetPostprocessor.Suppress(
                       new[] { target }))
            {
                Assert.That(
                    OptimizationAssetPostprocessor.IsSuppressed(target),
                    Is.True);
                Assert.That(
                    OptimizationAssetPostprocessor.IsSuppressed(other),
                    Is.False);
            }

            Assert.That(
                OptimizationAssetPostprocessor.IsSuppressed(target),
                Is.False);
        }
    }
}
