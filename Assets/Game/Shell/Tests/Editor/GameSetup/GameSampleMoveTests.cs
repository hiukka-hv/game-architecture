using System.IO;
using Game.Editor;
using Game.Menu;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Game.Tests
{
    public sealed class GameSampleMoveTests
    {
        private const string Package = "Assets/Samples/MoveTestPackage";
        private const string Sample = Package + "/1.0.0/Content";
        private const string Game = "MoveTestGame";
        private const string GameFolder = "Assets/Game/" + Game;
        private const string PrefabPath = Sample + "/Menu/Prefabs/MenuScreen.prefab";
        private const string ConfigPath = Sample + "/Menu/Configs/MenuScreenConfig.asset";
        private const string TakenPath = Sample + "/Shared/Configs/Taken.asset";

        [SetUp]
        public void CreateSampleAndGame()
        {
            Directory.CreateDirectory(Sample + "/Menu/Prefabs");
            Directory.CreateDirectory(Sample + "/Menu/Configs");
            Directory.CreateDirectory(Sample + "/Shared/Configs");
            Directory.CreateDirectory(GameFolder + "/Shared/Configs");
            AssetDatabase.Refresh();
            var screen = new GameObject("MenuScreen");
            GameObject saved = PrefabUtility.SaveAsPrefabAsset(screen, PrefabPath);
            Assert.That(saved, Is.Not.Null, PrefabPath);
            Object.DestroyImmediate(screen);
            var config = ScriptableObject.CreateInstance<MenuScreenConfig>();
            AssetDatabase.CreateAsset(config, ConfigPath);
            using (var serialized = new SerializedObject(config))
            {
                serialized.FindProperty("prefab").objectReferenceValue = saved;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }

            // Saved before the next asset is created, or the reference is lost.
            AssetDatabase.SaveAssets();

            AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<MenuScreenConfig>(), TakenPath);
            AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<MenuScreenConfig>(),
                GameFolder + "/Shared/Configs/" + Game + "Taken.asset");
            AssetDatabase.SaveAssets();
        }

        [TearDown]
        public void DeleteFolders()
        {
            AssetDatabase.DeleteAsset(GameFolder);
            AssetDatabase.DeleteAsset(Package);
            if (AssetDatabase.IsValidFolder("Assets/Samples") &&
                AssetDatabase.FindAssets(string.Empty, new[] { "Assets/Samples" }).Length == 0)
            {
                AssetDatabase.DeleteAsset("Assets/Samples");
            }
        }

        [Test]
        public void Move_PutsTheSampleInTheGameKeepingGuidsAndReferences()
        {
            string prefabGuid = AssetDatabase.AssetPathToGUID(PrefabPath);
            string configGuid = AssetDatabase.AssetPathToGUID(ConfigPath);

            GameSampleMove.Result result = GameSampleMove.Move(Sample, GameFolder);

            string prefab = GameFolder + "/Menu/Prefabs/" + Game + "MenuScreen.prefab";
            string config = GameFolder + "/Menu/Configs/" + Game + "MenuScreenConfig.asset";
            Assert.That(result.Moved, Is.EquivalentTo(new[] { prefab, config }));
            Assert.That(AssetDatabase.AssetPathToGUID(prefab), Is.EqualTo(prefabGuid));
            Assert.That(AssetDatabase.AssetPathToGUID(config), Is.EqualTo(configGuid));
            Assert.That(AssetDatabase.GetAssetPath(AssetDatabase.LoadAssetAtPath<MenuScreenConfig>(config).Prefab),
                Is.EqualTo(prefab), "the config still points at the moved prefab");
            Assert.That(result.Kept, Is.EqualTo(new[] { TakenPath }), "the game's own file is left alone");
            Assert.That(AssetDatabase.IsValidFolder(Sample + "/Menu"), Is.False, "emptied folders go");
            Assert.That(AssetDatabase.IsValidFolder(Sample + "/Shared/Configs"), Is.True);
        }

        [TestCase("Assets/Samples/P/1.0.0/Shell/Splash/Prefabs/SplashScreen.prefab", "Assets/Samples/P/1.0.0/Shell")]
        [TestCase("Assets/Samples/P/1.0.0/Shell", "Assets/Samples/P/1.0.0/Shell")]
        [TestCase("Assets/Samples/P/1.0.0", null)]
        [TestCase("Assets/Game/Fruit/Menu", null)]
        public void SampleRootOf_ReadsTheSampleFolder(string path, string expected)
        {
            Assert.That(GameSampleMove.SampleRootOf(path), Is.EqualTo(expected));
        }

        [Test]
        public void Destination_KeepsTheFoldersAndNamesTheFileAfterTheGame()
        {
            const string root = "Assets/Samples/P/1.0.0/Shell";
            Assert.That(GameSampleMove.Destination(root + "/Splash/Scenes/Splash.unity", root, "Assets/Game/Fruit"),
                Is.EqualTo("Assets/Game/Fruit/Splash/Scenes/FruitSplash.unity"));
            Assert.That(GameSampleMove.Destination(root + "/FruitReadme.asset", root, "Assets/Game/Fruit"),
                Is.EqualTo("Assets/Game/Fruit/FruitReadme.asset"));
        }
    }
}
