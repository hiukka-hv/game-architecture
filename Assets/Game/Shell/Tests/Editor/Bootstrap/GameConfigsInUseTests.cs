using System;
using System.Collections.Generic;
using Game.Bootstrap;
using Game.Editor;
using Game.Splash;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Game.Tests
{
    /// <summary>Editor windows edit the config the project runs with, and copy a package's into the game.</summary>
    public sealed class GameConfigsInUseTests
    {
        private readonly List<Object> _created = new List<Object>();

        [TearDown]
        public void DestroyCreatedObjects()
        {
            foreach (Object created in _created)
            {
                Object.DestroyImmediate(created);
            }

            _created.Clear();
        }

        [Test]
        public void Resolve_WhenATemplateAndAGameSupplyOne_UsesTheGames()
        {
            var shell = Create<SplashConfig>();
            var templates = Create<SplashConfig>();
            var games = Create<SplashConfig>();
            GameFeatureSet template = CreateSet("a-template", templates, GameFeatureLayer.Template);
            GameFeatureSet game = CreateSet("b-game", games, GameFeatureLayer.Game);

            Assert.That(GameConfigsInUse.Resolve(new[] { template, game }, shell), Is.SameAs(games));
        }

        [Test]
        public void Resolve_WithoutAReplacement_UsesTheShells()
        {
            var shell = Create<SplashConfig>();

            Assert.That(GameConfigsInUse.Resolve(Array.Empty<GameFeatureSet>(), shell), Is.SameAs(shell));
        }

        [TestCase("SplashConfig", "Assets/Game/FoodSort/Configs/FoodSortSplashConfig.asset")]
        [TestCase("FoodSortSplashConfig", "Assets/Game/FoodSort/Configs/FoodSortSplashConfig.asset")]
        public void CopyPathFor_PutsTheCopyInTheGamesConfigsWithItsName(string configName, string expected)
        {
            const string featureSet = "Assets/Game/FoodSort/Resources/GameFeatures/FoodSortFeatureSet.asset";

            Assert.That(GameConfigsInUse.CopyPathFor(featureSet, configName), Is.EqualTo(expected));
        }

        [Test]
        public void FindGameFeatureSetPath_PicksTheGamesSetNotATemplatesOrAPackages()
        {
            const string template = "Packages/com.example.template/Resources/GameFeatures/TemplateFeatureSet.asset";
            const string templateInAssets = "Assets/Game/LevelBase/Resources/GameFeatures/GameplayFeatureSet.asset";
            const string game = "Assets/Game/FoodSort/Resources/GameFeatures/FoodSortFeatureSet.asset";
            var layers = new Dictionary<string, GameFeatureLayer?>
            {
                [template] = GameFeatureLayer.Template,
                [templateInAssets] = GameFeatureLayer.Template,
                [game] = GameFeatureLayer.Game
            };

            Assert.That(GameConfigsInUse.FindGameFeatureSetPath(layers.Keys, path => layers[path]), Is.EqualTo(game));
        }

        [Test]
        public void FindGameFeatureSetPath_WithoutAGameSet_ExplainsWhatToCreate()
        {
            const string template = "Assets/Game/LevelBase/Resources/GameFeatures/GameplayFeatureSet.asset";

            InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() =>
                GameConfigsInUse.FindGameFeatureSetPath(new[] { template }, _ => GameFeatureLayer.Template));

            StringAssert.Contains("no feature set of layer Game", exception.Message);
        }

        private GameFeatureSet CreateSet(string name, ScriptableObject config, GameFeatureLayer layer)
        {
            var featureSet = Create<GameFeatureSet>();
            featureSet.name = name;
            using (var serialized = new SerializedObject(featureSet))
            {
                serialized.FindProperty("layer").enumValueIndex = (int)layer;
                SerializedProperty configs = serialized.FindProperty("configs");
                configs.arraySize = 1;
                configs.GetArrayElementAtIndex(0).objectReferenceValue = config;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }

            return featureSet;
        }

        private T Create<T>() where T : ScriptableObject
        {
            var created = ScriptableObject.CreateInstance<T>();
            _created.Add(created);
            return created;
        }
    }
}
