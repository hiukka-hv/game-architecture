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
    }
}
