using System.IO;
using NUnit.Framework;
using UnityArchitect.Platforms.Unity.Adjust.Editor;
using UnityEditor;

namespace UnityArchitect.Platforms.Unity.Adjust.Tests
{
    public sealed class AdjustSdkSettingsBootstrapTests
    {
        private const string Folder = "Assets/AdjustSdkSettingsBootstrapTests";
        private const string Path = Folder + "/Resources/AdjustSettings.asset";

        [TearDown]
        public void DeleteFolder()
        {
            AssetDatabase.DeleteAsset(Folder);
        }

        [Test]
        public void EnsureSettings_CreatesTheSdkSettingsOnceAndNeverReplacesThem()
        {
            Assert.That(AssetDatabase.FindAssets("t:" + nameof(AdjustSdk.AdjustSettings)), Is.Empty,
                "the repository keeps no SDK settings of its own");

            Assert.That(AdjustSdkSettingsBootstrap.EnsureSettings(Path), Is.EqualTo(Path));
            string written = File.ReadAllText(Path);

            Assert.That(AssetDatabase.LoadAssetAtPath<AdjustSdk.AdjustSettings>(Path), Is.Not.Null);
            Assert.That(AdjustSdkSettingsBootstrap.EnsureSettings(Path), Is.Null);
            Assert.That(File.ReadAllText(Path), Is.EqualTo(written));
        }
    }
}
