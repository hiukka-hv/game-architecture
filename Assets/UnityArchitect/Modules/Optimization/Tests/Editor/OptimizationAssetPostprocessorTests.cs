using NUnit.Framework;

namespace UnityArchitect.Platforms.Unity.Optimization.Editor.Tests
{
    public sealed class OptimizationAssetPostprocessorTests
    {
        [Test]
        public void GetVersion_WhenCreated_IsPositive()
        {
            var processor = new OptimizationAssetPostprocessor();

            Assert.That(processor.GetVersion(), Is.GreaterThan(0u));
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
    }
}
