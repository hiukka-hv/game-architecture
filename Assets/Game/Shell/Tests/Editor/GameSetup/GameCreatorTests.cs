using System;
using System.Collections.Generic;
using System.IO;
using Game.Bootstrap;
using Game.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Game.Tests
{
    public sealed class GameCreatorTests
    {
        private const string Game = "CreateTestGame";
        private const string GameFolder = "Assets/Game/" + Game;
        private const string Samples = "Temp/GameCreatorTests";
        private const string SceneGuid = "0a1b2c3d4e5f60718293a4b5c6d7e8f9";

        private static readonly GameContentSample[] Content =
        {
            new GameContentSample("Shell", Samples + "/Shell", false),
            new GameContentSample("Probe", Samples + "/Probe", true),
            new GameContentSample("Other", Samples + "/Other", true),
        };

        [SetUp]
        public void WriteSamples()
        {
            DeleteAll();
            Write("Shell/Menu/Notes.txt", "shell");
            File.WriteAllText(Samples + "/Shell/Menu/Notes.txt.meta",
                $"fileFormatVersion: 2\nguid: {SceneGuid}\nTextScriptImporter:\n  externalObjects: {{}}\n");
            Write("Probe/Levels/One.txt", "level");
            Write("Other/Two.txt", "other");
        }

        [TearDown]
        public void DeleteAll()
        {
            AssetDatabase.DeleteAsset(GameFolder);
            if (Directory.Exists(Samples))
            {
                Directory.Delete(Samples, true);
            }
        }

        [Test]
        public void CopyContent_TakesTheShellAndOnlyTheChosenExample_IntoItsOwnFolder()
        {
            var report = new List<string>();

            GameCreator.CopyContent(Game, "Probe", Content, report);
            AssetDatabase.Refresh();

            Assert.That(AssetDatabase.GUIDToAssetPath(SceneGuid), Is.EqualTo(GameFolder + "/Menu/Notes.txt"),
                "a copied file keeps its GUID");
            Assert.That(File.Exists(GameFolder + "/Gameplay/Probe/Levels/One.txt"), Is.True);
            Assert.That(Directory.Exists(GameFolder + "/Gameplay/Other"), Is.False);
            Assert.That(report, Is.EqualTo(new[] { "Shell: 1 files", "Sample Game (Probe): 1 files" }));
        }

        [Test]
        public void CopyContent_LeavesTheGamesFilesAlone_AlsoOnesItMovedElsewhere()
        {
            GameCreator.CopyContent(Game, null, Content, new List<string>());
            AssetDatabase.Refresh();
            AssetDatabase.MoveAsset(GameFolder + "/Menu/Notes.txt", GameFolder + "/Renamed.txt");
            var report = new List<string>();

            GameCreator.CopyContent(Game, null, Content, report);

            Assert.That(File.Exists(GameFolder + "/Menu/Notes.txt"), Is.False);
            Assert.That(report[0], Is.EqualTo("Shell: 0 files"));
            Assert.That(report[1], Does.Contain("Menu/Notes.txt"));
        }

        [Test]
        public void CopyContent_FailingHalfway_DeletesWhatItWrote()
        {
            var broken = new[] { Content[0], new GameContentSample("Gone", Samples + "/Gone", false) };

            Assert.Throws<DirectoryNotFoundException>(() =>
                GameCreator.CopyContent(Game, null, broken, new List<string>()));

            Assert.That(File.Exists(GameFolder + "/Menu/Notes.txt"), Is.False);
            Assert.That(File.Exists(GameFolder + "/Menu/Notes.txt.meta"), Is.False);
        }

        [Test]
        public void SetUpFeatureSet_WithoutAnExample_CreatesTheGames()
        {
            GameCreator.SetUpFeatureSet(Game, new List<string>());

            Assert.That(GameSetupWiring.FindGameFeatureSet(Game).Layer, Is.EqualTo(GameFeatureLayer.Game));
        }

        [Test]
        public void SetUpFeatureSet_WithAnExample_MakesItsFeatureSetAndManifestTheGames()
        {
            string example = GameFolder + "/Gameplay/Probe/GameFeatures/ProbeFeatureSet.asset";
            string manifestPath = GameFolder + "/Gameplay/Probe/Configs/ProbeManifest.asset";
            CreateAsset<GameFeatureSet>(example, "layer", property => property.intValue = (int)GameFeatureLayer.Example);
            CreateAsset<AddressablesManifest>(manifestPath, "examples", property => property.boolValue = true);
            string guid = AssetDatabase.AssetPathToGUID(example);

            GameCreator.SetUpFeatureSet(Game, new List<string>());

            GameFeatureSet featureSet = GameSetupWiring.FindGameFeatureSet(Game);
            Assert.That(AssetDatabase.GetAssetPath(featureSet), Is.EqualTo(GameSetupWiring.FeatureSetPath(Game)));
            Assert.That(AssetDatabase.AssetPathToGUID(GameSetupWiring.FeatureSetPath(Game)), Is.EqualTo(guid));
            Assert.That(AssetDatabase.IsValidFolder(GameFolder + "/Gameplay/Probe/GameFeatures"), Is.False);
            Assert.That(AssetDatabase.LoadAssetAtPath<AddressablesManifest>(manifestPath).Examples, Is.False,
                "a build carries what the game now owns");
        }

        [TestCase("fruit", null, "", "PascalCase")]
        [TestCase("Fruit", "Missing", "", "No installed package has an example")]
        [TestCase("Fruit", "Probe", "Assets/Game/Candy/GameFeatures/A.asset", "already holds Candy")]
        [TestCase("Fruit", null, "Assets/Game/Fruit/GameFeatures/A.asset", "already created")]
        [TestCase("Fruit", "Probe", "Packages/p/GameFeatures/A.asset", null)]
        public void FindProblem_NamesWhatStopsTheGame(string game, string example, string featureSet, string expected)
        {
            string[] paths = featureSet.Length == 0 ? Array.Empty<string>() : new[] { featureSet };

            string problem = GameCreator.FindProblem(game, example, Content, paths, path => GameFeatureLayer.Game);

            Assert.That(problem, expected == null ? Is.Null : Does.Match(expected));
        }

        [Test]
        public void TitleOf_ShowsTheOnlyExampleAsSampleGame_AndTellsSeveralApart()
        {
            var one = new[] { Content[0], Content[1] };

            Assert.That(GameContentSamples.TitleOf(one[1], one), Is.EqualTo("Sample Game"));
            Assert.That(GameContentSamples.TitleOf(one[0], one), Is.EqualTo("Shell"));
            Assert.That(GameContentSamples.TitleOf(Content[1], Content), Is.EqualTo("Sample Game (Probe)"));
        }

        [Test]
        public void Samples_AreTheBasePackagesOnly_AndAnExampleIsKnownByItsFeatureSet()
        {
            Write("Probe/GameFeatures/ProbeFeatureSet.asset", "MonoBehaviour:\n  layer: 2\n");

            Assert.That(GameContentSamples.IsBasePackage("com.unityarchitect.levelbase"), Is.True);
            Assert.That(GameContentSamples.IsBasePackage("com.unity.inputsystem"), Is.False);
            Assert.That(GameContentSamples.IsExample(Samples + "/Probe"), Is.True);
            Assert.That(GameContentSamples.IsExample(Samples + "/Shell"), Is.False);
        }

        private static void Write(string path, string text)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Samples + "/" + path) ?? Samples);
            File.WriteAllText(Samples + "/" + path, text);
        }

        private static void CreateAsset<T>(string path, string field, Action<SerializedProperty> write)
            where T : ScriptableObject
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path) ?? GameFolder);
            AssetDatabase.Refresh();
            T asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            using (var serialized = new SerializedObject(asset))
            {
                write(serialized.FindProperty(field));
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }

            AssetDatabase.SaveAssets();
        }
    }
}
