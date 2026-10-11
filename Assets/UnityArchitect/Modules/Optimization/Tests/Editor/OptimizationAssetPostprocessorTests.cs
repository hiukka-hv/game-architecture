using NUnit.Framework;

namespace UnityArchitect.Platforms.Unity.Optimization.Editor.Tests
{
    [NonParallelizable]
    public sealed class OptimizationAssetPostprocessorTests
    {
        [Test]
        public void GetVersion_WhenCreated_IsPositive()
        {
            var processor = new OptimizationAssetPostprocessor();

            Assert.That(processor.GetVersion(), Is.EqualTo(3u));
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
