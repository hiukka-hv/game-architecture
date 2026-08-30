using NUnit.Framework;
using UnityEditor;

namespace UnityArchitect.Platforms.Unity.Optimization.Editor.Tests
{
    public sealed class OptimizationPlatformResolverTests
    {
        [TestCase(BuildTargetGroup.Android, "Android")]
        [TestCase(BuildTargetGroup.iOS, "iPhone")]
        [TestCase(BuildTargetGroup.WebGL, "WebGL")]
        [TestCase(BuildTargetGroup.Standalone, "Standalone")]
        [TestCase(BuildTargetGroup.WSA, "Windows Store Apps")]
        [TestCase(BuildTargetGroup.Switch, "Nintendo Switch")]
        public void GetImporterPlatformName_WhenKnownGroup_ReturnsUnityKey(
            BuildTargetGroup group,
            string expected)
        {
            Assert.That(
                OptimizationPlatformResolver.GetImporterPlatformName(group),
                Is.EqualTo(expected));
        }

        [Test]
        public void GetImporterPlatformName_WhenGroupIsUnknown_FailsClosed()
        {
            Assert.That(
                OptimizationPlatformResolver.GetImporterPlatformName(
                    BuildTargetGroup.Unknown),
                Is.Empty);
        }

        [Test]
        public void ResolveActive_WhenCalled_ReturnsDetectedEnvironment()
        {
            var resolver = new OptimizationPlatformResolver();

            OptimizationModels.PlatformDescriptor descriptor =
                resolver.ResolveActive();

            Assert.That(descriptor, Is.Not.Null);
            Assert.That(descriptor.DisplayName, Is.Not.Empty);
            if (descriptor.IsSupported)
            {
                Assert.That(descriptor.ImporterPlatformName, Is.Not.Empty);
            }
        }
    }
}
