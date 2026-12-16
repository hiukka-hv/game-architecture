using System.IO;
using System.Linq;
using Game.Bootstrap;
using Game.Configuration;
using Game.Editor;
using Game.Menu;
using Game.Persistent.ApplicationUi;
using Game.Splash;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Game.Tests
{
    public sealed class GameScreenCustomizerTests
    {
        private const string Source = "Assets/Game/CustomizeTestSource";
        private const string Game = "CustomizeTestGame";
        private const string GameFolder = "Assets/Game/" + Game;
        private const string PrefabPath = Source + "/Menu/Prefabs/MenuScreen.prefab";
        private const string ConfigPath = Source + "/Menu/Configs/MenuScreenConfig.asset";

        [SetUp]
        public void CreateSourceAndGame()
        {
            Directory.CreateDirectory(Source + "/Menu/Prefabs");
            Directory.CreateDirectory(Source + "/Menu/Configs");
            Directory.CreateDirectory(GameFolder + "/Resources/GameFeatures");
            AssetDatabase.Refresh();
            var screen = new GameObject("MenuScreen");
            PrefabUtility.SaveAsPrefabAsset(screen, PrefabPath);
            Object.DestroyImmediate(screen);
            var config = ScriptableObject.CreateInstance<MenuScreenConfig>();
            AssetDatabase.CreateAsset(config, ConfigPath);
            using (var serialized = new SerializedObject(config))
            {
                serialized.FindProperty("prefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }

            AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<GameFeatureSet>(),
                GameFolder + "/Resources/GameFeatures/" + Game + "FeatureSet.asset");
            AssetDatabase.SaveAssets();
        }

        [TearDown]
        public void DeleteFolders()
        {
            AssetDatabase.DeleteAsset(GameFolder);
            AssetDatabase.DeleteAsset(Source);
        }

        [Test]
        public void Customize_GivesTheGameAConfigAndAVariantOfTheScreen()
        {
            var source = AssetDatabase.LoadAssetAtPath<MenuScreenConfig>(ConfigPath);

            string variantPath = GameScreenCustomizer.Customize(source, GameFolder);

            Assert.That(variantPath, Is.EqualTo(GameFolder + "/Menu/Prefabs/" + Game + "MenuScreen.prefab"));
            var variant = AssetDatabase.LoadAssetAtPath<GameObject>(variantPath);
            Assert.That(PrefabUtility.GetPrefabAssetType(variant), Is.EqualTo(PrefabAssetType.Variant));
            Assert.That(PrefabUtility.GetCorrespondingObjectFromSource(variant),
                Is.SameAs(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath)));
            var copy = AssetDatabase.LoadAssetAtPath<MenuScreenConfig>(
                GameFolder + "/Menu/Configs/" + Game + "MenuScreenConfig.asset");
            Assert.That(copy, Is.Not.Null);
            Assert.That(copy.Prefab, Is.SameAs(variant));
            Assert.That(source.Prefab, Is.SameAs(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath)),
                "the package's config is left alone");
            Assert.That(GameSetupWiring.FindGameFeatureSet(Game).Configs, Does.Contain(copy));

            Assert.That(GameScreenCustomizer.Customize(source, GameFolder), Is.EqualTo(variantPath),
                "a second run keeps the game's variant");
        }

        [Test]
        public void PrefabField_FindsTheMarkedScreenFieldOfEachScreenConfig()
        {
            Assert.That(Field<MenuScreenConfig>(), Is.EqualTo("prefab"));
            Assert.That(Field<ApplicationUiConfig>(), Is.EqualTo("prefab"));
            Assert.That(Field<SplashConfig>(), Is.EqualTo("screenPrefab"));
            Assert.That(Field<GameRuntimeConfig>(), Is.Null);
        }

        [Test]
        public void Destination_PutsTheCopyInTheSceneFolderOfTheGameWithItsName()
        {
            Assert.That(GameScreenCustomizer.Destination("Packages/p/Shell/Persistent/Prefabs/ApplicationUi/ApplicationUi.prefab",
                    "Packages/p/Shell/Persistent/Configs/Services/ApplicationUi/ApplicationUiConfig.asset", "Assets/Game/Fruit",
                    "Prefabs"),
                Is.EqualTo("Assets/Game/Fruit/Persistent/Prefabs/FruitApplicationUi.prefab"));
            Assert.That(GameScreenCustomizer.Destination("Packages/p/X/Screen.prefab", "Packages/p/X/ScreenConfig.asset",
                    "Assets/Game/Fruit", "Prefabs"),
                Is.EqualTo("Assets/Game/Fruit/Shared/Prefabs/FruitScreen.prefab"));
        }

        private static string Field<T>() where T : ScriptableObject
        {
            var config = ScriptableObject.CreateInstance<T>();
            try
            {
                return GameScreenCustomizer.PrefabField(config)?.Name;
            }
            finally
            {
                Object.DestroyImmediate(config);
            }
        }
    }
}
