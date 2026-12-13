using NUnit.Framework;
using UnityArchitect.Platforms.Unity.Scene.Editor;
using UnityEditor.PackageManager;

namespace UnityArchitect.Platforms.Unity.Scene.Tests
{
    public sealed class ScenePackagedGameEditorTests
    {
        [TestCase(PackageSource.Registry)]
        [TestCase(PackageSource.Git)]
        [TestCase(PackageSource.LocalTarball)]
        [TestCase(PackageSource.BuiltIn)]
        public void IsReadOnlySource_WhenUnityKeepsThePackageImmutable_IsTrue(PackageSource source)
        {
            Assert.That(SceneCatalogEditorUtility.IsReadOnlySource(source), Is.True);
        }

        [TestCase(PackageSource.Embedded)]
        [TestCase(PackageSource.Local)]
        public void IsReadOnlySource_WhenThePackageIsEditable_IsFalse(PackageSource source)
        {
            Assert.That(SceneCatalogEditorUtility.IsReadOnlySource(source), Is.False);
        }

        [Test]
        public void IsReadOnlySource_WhenTheSceneIsInAssets_IsFalse()
        {
            Assert.That(SceneCatalogEditorUtility.IsReadOnlySource(null), Is.False);
        }

        [Test]
        public void IsReadOnlyScene_WhenTheSceneIsInAssets_IsFalse()
        {
            Assert.That(SceneCatalogEditorUtility.IsReadOnlyScene("Assets/Scenes/Example.unity"), Is.False);
        }

        [TestCase("Packages/com.example.shell/Scenes/Menu.unity", true, ExpectedResult = true)]
        [TestCase("", false, ExpectedResult = true)]
        [TestCase("Assets/Scenes/Sandbox.unity", false, ExpectedResult = false)]
        public bool ShouldPlayThroughBootstrap_ForCatalogAndUnsavedScenesOnly(string activePath, bool isCatalogScene)
        {
            return SceneCatalogPlayModeCoordinator.ShouldPlayThroughBootstrap(activePath, isCatalogScene);
        }
    }
}
