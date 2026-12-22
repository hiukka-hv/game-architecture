using Game.Editor;
using NUnit.Framework;
using UnityArchitect.Platforms.Unity.Automation.Editor;
using UnityEditor;
using UnityEngine;

namespace Game.Tests
{
    public sealed class AddressablesCommandTests
    {
        private const string Folder = "Assets/AddressablesCommandTests";

        [TearDown]
        public void DeleteFolder()
        {
            AssetDatabase.DeleteAsset(Folder);
        }

        [Test]
        public void Register_WhenTheManifestIsMissing_FailsWithoutWriting()
        {
            UnityAutomationCommandResult result = new AddressablesRegisterCommand().Execute(
                "{\"manifest\":\"Assets/Missing/Editor/MissingAddressablesManifest.asset\"," +
                "\"entries\":[{\"asset\":\"Assets/Missing.prefab\",\"group\":\"Menu\"}]}");

            Assert.That(result.Passed, Is.False);
            Assert.That(result.Message, Does.Contain("No AddressablesManifest"));
        }

        [Test]
        public void Register_WhenTheManifestIsNotAnOwnerManifest_FailsWithD10()
        {
            AssetDatabase.CreateFolder("Assets", "AddressablesCommandTests");
            string path = Folder + "/Content.asset";
            AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<AddressablesManifest>(), path);

            UnityAutomationCommandResult result = new AddressablesRegisterCommand().Execute(
                "{\"manifest\":\"" + path + "\",\"entries\":[{\"asset\":\"" + path + "\",\"group\":\"Menu\"}]}");

            Assert.That(result.Passed, Is.False);
            Assert.That(result.Message, Does.StartWith("D10:"));
        }

        [Test]
        public void Sync_WithoutApply_OnlyReportsTheDrift()
        {
            UnityAutomationCommandResult result = new AddressablesSyncCommand().Execute("{}");

            Assert.That(result.Passed, Is.True);
            Assert.That(result.OutputJson, Does.Contain("\"changes\":[]"));
        }
    }
}
