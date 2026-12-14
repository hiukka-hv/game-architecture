using Game.Editor;
using NUnit.Framework;
using UnityEditor;

namespace Game.Tests
{
    /// <summary>A new project gets the shell's Bootstrap scene first in Build Settings, with its scenes kept.</summary>
    public sealed class ShellProjectSetupTests
    {
        [Test]
        public void BootstrapSceneGuid_NamesTheShellsBootstrapScene()
        {
            string path = AssetDatabase.GUIDToAssetPath(ShellProjectSetup.BootstrapSceneGuid);

            Assert.That(path, Does.EndWith("/Bootstrap.unity"));
        }

        [Test]
        public void WithBootstrapFirst_PutsBootstrapFirstAndKeepsTheOtherScenes()
        {
            var scenes = new[]
            {
                new EditorBuildSettingsScene("Assets/Scenes/SampleScene.unity", true),
                new EditorBuildSettingsScene("Packages/x/Bootstrap.unity", false)
            };

            EditorBuildSettingsScene[] result = ShellProjectSetup.WithBootstrapFirst(scenes, "Packages/x/Bootstrap.unity");

            Assert.That(result.Length, Is.EqualTo(2));
            Assert.That(result[0].path, Is.EqualTo("Packages/x/Bootstrap.unity"));
            Assert.That(result[0].enabled, Is.True);
            Assert.That(result[1].path, Is.EqualTo("Assets/Scenes/SampleScene.unity"));
        }
    }
}
