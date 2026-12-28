using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.Bootstrap;
using Game.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Game.Tests
{
    public sealed class GameSetupTests
    {
        private const string SourceProject = "Assets/Game/SetupTestSource";
        private const string Game = "SetupTestGame";
        private const string Example = SourceProject + "/Gameplay/Examples/Probe/";
        private const string ConfigPath = Example + "Configs/ProbeConfig.asset";
        private const string DataPath = Example + "Configs/ProbeData.asset";
        private const string FeatureSetPath = Example + "Resources/GameFeatures/ProbeFeatureSet.asset";
        private const string GameConfigPath = "Assets/Game/" + Game + "/Gameplay/Configs/SetupTestGameConfig.asset";
        private const string GameDataPath = "Assets/Game/" + Game + "/Gameplay/Configs/SetupTestGameData.asset";

        private Func<string, GameSetupGitState> _git;

        [SetUp]
        public void CreateExample()
        {
            _git = GameSetupGit.Check;
            Directory.CreateDirectory(Example + "Configs");
            Directory.CreateDirectory(Example + "Resources/GameFeatures");
            AssetDatabase.Refresh();
            var data = ScriptableObject.CreateInstance<GameSetupTestAsset>();
            AssetDatabase.CreateAsset(data, DataPath);
            var config = ScriptableObject.CreateInstance<GameSetupTestAsset>();
            config.link = data;
            config.key = AssetDatabase.AssetPathToGUID(DataPath);
            AssetDatabase.CreateAsset(config, ConfigPath);
            var featureSet = ScriptableObject.CreateInstance<GameFeatureSet>();
            AssetDatabase.CreateAsset(featureSet, FeatureSetPath);
            using (var serialized = new SerializedObject(featureSet))
            {
                serialized.FindProperty("layer").intValue = (int)GameFeatureLayer.Example;
                SerializedProperty configs = serialized.FindProperty("configs");
                configs.arraySize = 1;
                configs.GetArrayElementAtIndex(0).objectReferenceValue = config;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }

            AssetDatabase.SaveAssets();
        }

        [TearDown]
        public void DeleteFolders()
        {
            GameSetupGit.Check = _git;
            AssetDatabase.DeleteAsset(SourceProject);
            AssetDatabase.DeleteAsset("Assets/Game/" + Game);
        }

        private static List<GameSetupRow> Plan()
        {
            var record = AssetDatabase.LoadAssetAtPath<GameSetupRecord>(GameSetupPlanner.RecordPath(Game));
            GameFeatureSet own = GameSetupWiring.FindGameFeatureSet(Game);
            return GameSetupPlanner.Plan(ExampleSources(), Game, record, own != null ? own.Configs : null);
        }

        private static IEnumerable<GameSetupSource> ExampleSources()
        {
            return GameSetupSources.Find(new[] { FeatureSetPath }, Game)
                .Where(source => source.Kind == GameSetupKind.Example);
        }

        private static List<GameSetupRow> CreateAll()
        {
            List<GameSetupRow> rows = Plan();
            var record = AssetDatabase.LoadAssetAtPath<GameSetupRecord>(GameSetupPlanner.RecordPath(Game));
            GameSetupCopier.Create(rows, Game, record);
            GameSetupWiring.Wire(GameSetupPlanner.ToCreate(rows), Game,
                AssetDatabase.LoadAssetAtPath<GameSetupRecord>(GameSetupPlanner.RecordPath(Game)));
            return Plan();
        }

        private static GameSetupRow Row(IEnumerable<GameSetupRow> rows, string sourcePath)
        {
            return rows.Single(row => row.Source.Path == sourcePath);
        }

        private static void EditSource(string path, string key)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameSetupTestAsset>(path);
            asset.key = key;
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssets();
        }

        [Test]
        public void Find_ListsAnExamplesAssetsUnderItsAreaWithTheGamesName()
        {
            List<GameSetupRow> rows = Plan();

            Assert.That(rows.Select(row => row.CopyPath), Is.EquivalentTo(new[] { GameConfigPath, GameDataPath }));
            Assert.That(rows.All(row => row.State == GameSetupState.Missing && row.Selected), Is.True);
            Assert.That(Row(rows, ConfigPath).Source.Label, Is.EqualTo("Sample Game"));
            Assert.That(Row(rows, ConfigPath).Source.IsConfigRoot, Is.True);
            Assert.That(Row(rows, ConfigPath).Source.Dependencies,
                Is.EqualTo(new[] { AssetDatabase.AssetPathToGUID(DataPath) }));
        }

        [Test]
        public void Find_ListsAPackagesSampleConfigsUnderItsModuleInSharedServices()
        {
            const string Sample = "Assets/UnityArchitect/Providers/Adjust/Configs/AdjustConfig.asset";

            GameSetupSource source = GameSetupSources.Find(new string[0], Game)
                .Single(candidate => candidate.Path == Sample);

            Assert.That(source.Kind, Is.EqualTo(GameSetupKind.Package));
            Assert.That(source.Label, Is.EqualTo("Package: Adjust"));
            Assert.That(source.SelectedByDefault, Is.False);
            Assert.That(source.IsConfigRoot, Is.False);
            Assert.That(source.TargetPath(Game),
                Is.EqualTo($"Assets/Game/{Game}/Shared/Configs/Services/Adjust/{Game}AdjustConfig.asset"));
            Assert.That(GameSetupSources.ModuleOf("Packages/com.unityarchitect.adjust-integration"),
                Is.EqualTo("Adjust"));
            Assert.That(GameSetupSources.ModuleOf("Packages/com.unityarchitect.adjust/Adjust"), Is.EqualTo("Adjust"));
        }

        [Test]
        public void Create_MovesReferencesAndBareGuidsToTheCopiesAndWiresTheFeatureSet()
        {
            List<GameSetupRow> rows = CreateAll();

            var config = AssetDatabase.LoadAssetAtPath<GameSetupTestAsset>(GameConfigPath);
            var data = AssetDatabase.LoadAssetAtPath<GameSetupTestAsset>(GameDataPath);
            Assert.That(config.name, Is.EqualTo("SetupTestGameConfig"));
            Assert.That(config.link, Is.SameAs(data));
            Assert.That(config.key, Is.EqualTo(AssetDatabase.AssetPathToGUID(GameDataPath)));
            Assert.That(AssetDatabase.AssetPathToGUID(GameConfigPath),
                Is.Not.EqualTo(AssetDatabase.AssetPathToGUID(ConfigPath)));
            Assert.That(rows.All(row => row.State == GameSetupState.Unchanged), Is.True);
            GameFeatureSet own = GameSetupWiring.FindGameFeatureSet(Game);
            Assert.That(own.Configs, Is.EqualTo(new ScriptableObject[] { config }));
        }

        [Test]
        public void Create_OnASecondRun_WritesNothing()
        {
            List<GameSetupRow> rows = CreateAll();
            DateTime written = File.GetLastWriteTimeUtc(GameConfigPath);

            Assert.That(GameSetupPlanner.ToCreate(rows), Is.Empty);
            Assert.That(GameSetupCopier.Create(rows, Game, null), Is.Empty);
            Assert.That(File.GetLastWriteTimeUtc(GameConfigPath), Is.EqualTo(written));
        }

        [Test]
        public void Plan_TellsGameEditsFromTemplateUpdates()
        {
            CreateAll();
            EditSource(GameDataPath, "game");
            EditSource(ConfigPath, "template");

            List<GameSetupRow> rows = Plan();

            Assert.That(Row(rows, DataPath).State, Is.EqualTo(GameSetupState.GameEdited));
            Assert.That(Row(rows, ConfigPath).State, Is.EqualTo(GameSetupState.TemplateUpdated));
            Assert.That(GameSetupPlanner.ToCreate(rows), Is.Empty);
        }

        [Test]
        public void Replace_WritesTheUpdateUnderTheCopysGuid()
        {
            CreateAll();
            string guid = AssetDatabase.AssetPathToGUID(GameConfigPath);
            EditSource(ConfigPath, "template");
            List<GameSetupRow> rows = Plan();

            GameSetupCopier.Replace(Row(rows, ConfigPath), rows, Game,
                AssetDatabase.LoadAssetAtPath<GameSetupRecord>(GameSetupPlanner.RecordPath(Game)));

            Assert.That(AssetDatabase.AssetPathToGUID(GameConfigPath), Is.EqualTo(guid));
            Assert.That(File.ReadAllText(GameConfigPath), Does.Contain("key: template"));
            Assert.That(Row(Plan(), ConfigPath).State, Is.EqualTo(GameSetupState.Unchanged));
        }

        [Test]
        public void GitCheck_ReportsAnUncommittedCopyAsDirty()
        {
            CreateAll();

            Assert.That(GameSetupGit.Check(GameConfigPath), Is.Not.EqualTo(GameSetupGitState.Clean),
                "a copy git does not hold must block Replace");
        }

        [Test]
        public void Plan_NeverOffersToWriteOverAFileTheRecordDoesNotList()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(GameDataPath));
            AssetDatabase.Refresh();
            AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<GameSetupTestAsset>(), GameDataPath);
            string before = File.ReadAllText(GameDataPath);

            List<GameSetupRow> rows = CreateAll();

            Assert.That(Row(rows, DataPath).State, Is.EqualTo(GameSetupState.NameTaken));
            Assert.That(File.ReadAllText(GameDataPath), Is.EqualTo(before));
            Assert.That(AssetDatabase.LoadAssetAtPath<GameSetupTestAsset>(GameConfigPath).link, Is.SameAs(
                AssetDatabase.LoadAssetAtPath<GameSetupTestAsset>(DataPath)), "keeps the template's when no copy");
        }

        [Test]
        public void Plan_SkipsAConfigTheGamesFeatureSetAlreadyHas()
        {
            Directory.CreateDirectory("Assets/Game/" + Game + "/Configs");
            AssetDatabase.Refresh();
            var own = ScriptableObject.CreateInstance<GameSetupTestAsset>();
            AssetDatabase.CreateAsset(own, "Assets/Game/" + Game + "/Configs/Own.asset");
            List<GameSetupRow> rows = GameSetupPlanner.Plan(ExampleSources(), Game, null, new ScriptableObject[] { own });

            Assert.That(Row(rows, ConfigPath).State, Is.EqualTo(GameSetupState.GameHasOwn));
            Assert.That(Row(rows, DataPath).State, Is.EqualTo(GameSetupState.Missing));
        }

        [Test]
        public void Create_WhenAWriteFails_LeavesNoFileBehind()
        {
            List<GameSetupRow> rows = Plan();
            Directory.CreateDirectory(Path.GetDirectoryName(GameDataPath));
            File.WriteAllText(GameDataPath + ".meta", "fileFormatVersion: 2\nguid: " + GUID.Generate() + "\n");

            Assert.Throws<IOException>(() => GameSetupCopier.Create(rows, Game, null));
            Assert.That(File.Exists(GameConfigPath), Is.False);
            Assert.That(File.Exists(GameConfigPath + ".meta"), Is.False);
        }

        [Test]
        public void CopyAgain_BringsADeletedCopyBackUnderItsOldGuid()
        {
            CreateAll();
            string guid = AssetDatabase.AssetPathToGUID(GameDataPath);
            AssetDatabase.DeleteAsset(GameDataPath);
            List<GameSetupRow> rows = Plan();
            Assert.That(Row(rows, DataPath).State, Is.EqualTo(GameSetupState.CopyDeleted));

            GameSetupCopier.CopyAgain(Row(rows, DataPath), rows, Game,
                AssetDatabase.LoadAssetAtPath<GameSetupRecord>(GameSetupPlanner.RecordPath(Game)));

            Assert.That(AssetDatabase.AssetPathToGUID(GameDataPath), Is.EqualTo(guid));
            Assert.That(AssetDatabase.LoadAssetAtPath<GameSetupTestAsset>(GameConfigPath).link, Is.Not.Null);
        }
    }
}
