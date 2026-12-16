using System;
using System.IO;
using Game.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Game.Tests
{
    public sealed class AddressablesManifestTests
    {
        private const string Folder = "Assets/AddressablesManifestTests";

        [TearDown]
        public void DeleteFolder()
        {
            AssetDatabase.DeleteAsset(Folder);
        }

        // A missed sync ships a build without a popup or with a removed one still packed.
        [Test]
        public void Addressables_MatchTheManifests()
        {
            Assert.That(AddressablesSync.FindDrift(), Is.Empty,
                "Run Tools > Unity Architect > Sync Addressables.");
        }

        [Test]
        public void Registers_SkipsATemplatesExamplesOnlyWhenTheyComeFromAPackage()
        {
            var content = ScriptableObject.CreateInstance<AddressablesManifest>();
            var examples = ScriptableObject.CreateInstance<AddressablesManifest>();
            var serialized = new SerializedObject(examples);
            serialized.FindProperty("examples").boolValue = true;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            try
            {
                Assert.That(AddressablesSync.Registers("Packages/com.t/Editor/Content.asset", content), Is.True);
                Assert.That(AddressablesSync.Registers("Assets/Game/T/Editor/Examples.asset", examples), Is.True,
                    "the template's own repository runs its examples");
                Assert.That(AddressablesSync.Registers("Packages/com.t/Editor/Examples.asset", examples), Is.False,
                    "a game copies the examples it wants");
                Assert.That(AddressablesSync.Registers("Assets/x.asset", null), Is.False);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(content);
                UnityEngine.Object.DestroyImmediate(examples);
            }
        }

        [Test]
        public void TemplateExamples_AreRecognisedOnlyInsideAPackage()
        {
            Assert.That(TemplateExampleReferences.IsPackagedExample(
                "Packages/com.t/Gameplay/Examples/Mission/Hud.prefab"), Is.True);
            Assert.That(TemplateExampleReferences.IsPackagedExample(
                "Assets/Game/T/Gameplay/Examples/Mission/Hud.prefab"), Is.False, "the template's own repository");
            Assert.That(TemplateExampleReferences.IsPackagedExample(
                "Packages/com.t/Gameplay/Flow/Pause/PausePopup.prefab"), Is.False);
            Assert.That(TemplateExampleReferences.IsPackagedExample(
                "Assets/Samples/T/1.0.0/Mission/Prefabs/Hud/MissionHud.prefab"), Is.True, "an imported sample");
        }

        [Test]
        public void ExampleCopy_GoesToTheSameSceneFolderOfTheGameWithItsName()
        {
            Assert.That(TemplateExampleCopy.Destination(
                    "Packages/com.t/Gameplay/Examples/Mission/Prefabs/Hud/MissionHud.prefab", "Assets/Game/Fruit"),
                Is.EqualTo("Assets/Game/Fruit/Gameplay/Mission/Prefabs/Hud/FruitMissionHud.prefab"));
            Assert.That(TemplateExampleCopy.Destination(
                    "Packages/com.t/Gameplay/Examples/Popups/FruitWin.prefab", "Assets/Game/Fruit"),
                Is.EqualTo("Assets/Game/Fruit/Gameplay/Popups/FruitWin.prefab"));
            Assert.That(TemplateExampleCopy.Destination("Packages/com.t/Gameplay/Flow/X.prefab", "Assets/Game/Fruit"),
                Is.Null);
            Assert.That(TemplateExampleCopy.Destination(
                    "Assets/Samples/T/1.0.0/Mission/Prefabs/Hud/MissionHud.prefab", "Assets/Game/Fruit"),
                Is.EqualTo("Assets/Game/Fruit/Mission/Prefabs/Hud/FruitMissionHud.prefab"));
        }

        [Test]
        public void Collect_WhenTwoAssetsShareAFileName_Throws()
        {
            TextAsset first = CreateText("A/Same.txt");
            TextAsset second = CreateText("B/Same.txt");

            InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() =>
                AddressablesSync.Collect(new[] { Manifest((first, "Resident")), Manifest((second, "Menu")) }));

            StringAssert.Contains("address 'Same'", exception.Message);
        }

        [Test]
        public void Collect_WhenOneAssetIsListedInTwoGroups_Throws()
        {
            TextAsset asset = CreateText("Only.txt");

            Assert.Throws<InvalidOperationException>(() =>
                AddressablesSync.Collect(new[] { Manifest((asset, "Resident"), (asset, "Menu")) }));
        }

        [Test]
        public void Collect_UsesTheFileNameAsTheAddress()
        {
            TextAsset asset = CreateText("WinPopupData.txt");

            var wanted = AddressablesSync.Collect(new[] { Manifest((asset, " Gameplay ")) });

            Assert.That(wanted[0].Address, Is.EqualTo("WinPopupData"));
            Assert.That(wanted[0].Group, Is.EqualTo("Gameplay"));
        }

        private static TextAsset CreateText(string relative)
        {
            string path = Folder + "/" + relative;
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, relative);
            AssetDatabase.ImportAsset(path);
            return AssetDatabase.LoadAssetAtPath<TextAsset>(path);
        }

        private static AddressablesManifest Manifest(params (UnityEngine.Object Asset, string Group)[] entries)
        {
            AddressablesManifest manifest = ScriptableObject.CreateInstance<AddressablesManifest>();
            var list = new System.Collections.Generic.List<AddressablesManifest.Entry>();
            foreach ((UnityEngine.Object asset, string group) in entries)
            {
                list.Add(new AddressablesManifest.Entry(asset, group));
            }

            manifest.Replace(list);
            return manifest;
        }

        [TestCase("Packages/com.unityarchitect.core/Shell/Editor/ShellAddressablesManifest.asset", true)]
        [TestCase("Assets/Game/Fruit/Editor/FruitAddressablesManifest.asset", false)]
        [TestCase("", false)]
        public void SkipsMissingAssets_OnlyForAPackagesManifest(string path, bool skips)
        {
            Assert.That(AddressablesSync.SkipsMissingAssets(path), Is.EqualTo(skips));
        }
    }
}
