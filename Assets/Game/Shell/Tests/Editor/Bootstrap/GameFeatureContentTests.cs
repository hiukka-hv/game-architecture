using System;
using System.Collections.Generic;
using System.Linq;
using Game.ApplicationRouting;
using Game.Bootstrap;
using Game.Configuration;
using NUnit.Framework;
using UnityArchitect.Platforms.Unity.Localization;
using UnityArchitect.Platforms.Unity.Scene;
using UnityArchitect.Platforms.Unity.UINavigation;
using UnityArchitect.Systems.Localization;
using UnityEditor;
using UnityEngine;

namespace Game.Tests
{
    public sealed class GameFeatureContentTests
    {
        private const string RoutingPath = "Assets/Game/Shell/Shared/Configs/Flow/ApplicationRoutingConfig.asset";

        private readonly List<UnityEngine.Object> _created = new List<UnityEngine.Object>();

        [TearDown]
        public void DestroyCreatedObjects()
        {
            foreach (UnityEngine.Object created in _created)
            {
                UnityEngine.Object.DestroyImmediate(created);
            }

            _created.Clear();
        }

        [Test]
        public void Combine_WithoutFeatureSets_AddsNothing()
        {
            GameFeatureContent content = GameFeatureContent.Combine(Array.Empty<GameFeatureSet>());
            ApplicationRoutingConfig shell = LoadRouting();

            Assert.That(content.Installers, Is.Empty);
            Assert.That(content.PlayRoute, Is.Null);
            Assert.That(
                shell.CreateExtended(content.RoutingExtension),
                Is.SameAs(shell));
        }

        [Test]
        public void Combine_WhenLocalizationIsNotMarkedAsExtension_Throws()
        {
            GameFeatureSet featureSet = CreateSet("a", null, null);
            LocalizationConfig config = CreateLocalization(false, "ui.test.added", "Added");
            SetArray(featureSet, "localization", config);

            InvalidOperationException exception = Assert.Throws<InvalidOperationException>(
                () => GameFeatureContent.Combine(new[] { featureSet }));

            StringAssert.Contains("extending another config", exception.Message);
        }

        [Test]
        public void Combine_WhenAnEntryIsEmpty_NamesTheSetAndField()
        {
            GameFeatureSet featureSet = CreateSet("broken", null, null);
            SetArray(featureSet, "scenes", new UnityEngine.Object[] { null });

            InvalidOperationException exception = Assert.Throws<InvalidOperationException>(
                () => GameFeatureContent.Combine(new[] { featureSet }));

            StringAssert.Contains("'broken' field 'scenes'", exception.Message);
        }

        [Test]
        public void Extend_WithAnAddedRoute_LeavesTheShellAssetUnchanged()
        {
            ApplicationRoutingConfig shell = LoadRouting();
            int routeCount = shell.GetRoutes().Count;
            ApplicationRoute added = CreateRoute("template-test");

            ApplicationRoutingConfig extended = shell.CreateExtended(
                new ApplicationRoutingExtension(new[] { added }, Array.Empty<ApplicationRouteTransition>(), added));
            _created.Add(extended);

            extended.Validate();
            Assert.That(extended.PlayRoute, Is.SameAs(added));
            Assert.That(extended.GetRoutes(), Has.Count.EqualTo(routeCount + 1));
            Assert.That(shell.GetRoutes(), Has.Count.EqualTo(routeCount));
        }

        [Test]
        public void Extend_WithReplacements_UsesThemAndKeepsTheShellAssetUnchanged()
        {
            ApplicationRoutingConfig shell = LoadRouting();
            GameScene shellStartup = shell.StartupLoadingScene;
            ApplicationRoute shellInitial = shell.InitialRoute;
            ApplicationRoute menu = CreateRoute("template-menu");
            GameScene startup = CreateScene("template-startup-loading");
            GameScene navigation = CreateScene("template-navigation-loading");

            ApplicationRoutingConfig extended = shell.CreateExtended(new ApplicationRoutingExtension(
                new[] { menu }, Array.Empty<ApplicationRouteTransition>(), null, startup, navigation, menu));
            _created.Add(extended);

            extended.Validate();
            Assert.That(extended.StartupLoadingScene, Is.SameAs(startup));
            Assert.That(extended.NavigationLoadingScene, Is.SameAs(navigation));
            Assert.That(extended.InitialRoute, Is.SameAs(menu));
            Assert.That(extended.ResolveNavigationLoadingScene(menu, shellInitial), Is.SameAs(navigation));
            Assert.That(shell.StartupLoadingScene, Is.SameAs(shellStartup));
            Assert.That(shell.InitialRoute, Is.SameAs(shellInitial));
        }

        // A feature set in a bundle holds its own copy of each asset the built-in Bootstrap scene also references.
        [Test]
        public void Extend_WithCopiesOfTheShellsAssets_UsesTheRegisteredRouteAndItsOverrides()
        {
            ApplicationRoutingConfig shell = LoadRouting();
            ApplicationRoute registered = shell.InitialRoute;
            ApplicationRoute menuCopy = UnityEngine.Object.Instantiate(registered);
            ApplicationRoute level = CreateRoute("template-level");
            GameScene loading = CreateScene("template-loading");
            GameScene loadingCopy = UnityEngine.Object.Instantiate(loading);
            _created.Add(menuCopy);
            _created.Add(loadingCopy);

            ApplicationRoutingConfig extended = shell.CreateExtended(new ApplicationRoutingExtension(
                new[] { level }, new[] { Override(menuCopy, level, loadingCopy) }, level, null, loading, menuCopy));
            _created.Add(extended);

            extended.Validate();
            Assert.That(extended.InitialRoute, Is.SameAs(registered));
            Assert.That(extended.ResolveNavigationLoadingScene(registered, level), Is.SameAs(loadingCopy));
        }

        private static ApplicationRouteTransition Override(ApplicationRoute from, ApplicationRoute to, GameScene loading)
        {
            var transition = new ApplicationRouteTransition();
            foreach ((string field, object value) in new (string, object)[]
                         { ("fromRoute", from), ("toRoute", to), ("loadingScene", loading) })
            {
                typeof(ApplicationRouteTransition).GetField(field, System.Reflection.BindingFlags.Instance |
                    System.Reflection.BindingFlags.NonPublic).SetValue(transition, value);
            }

            return transition;
        }

        [TestCase("playRoute", "play route", GameFeatureLayer.Game)]
        [TestCase("initialRoute", "initial route", GameFeatureLayer.Game)]
        [TestCase("splashScene", "splash scene", GameFeatureLayer.Game)]
        [TestCase("startupLoadingScene", "startup loading scene", GameFeatureLayer.Template)]
        [TestCase("navigationLoadingScene", "navigation loading scene", GameFeatureLayer.Template)]
        public void Combine_WhenTwoSetsAtOneLayerReplaceTheSameDefault_Throws(
            string field, string what, GameFeatureLayer layer)
        {
            UnityEngine.Object value = CreateReplacement(field, "replacement");
            GameFeatureSet first = CreateSet("a", field, value);
            GameFeatureSet second = CreateSet("b", field, value);
            SetLayer(first, layer);
            SetLayer(second, layer);

            InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() =>
                GameFeatureContent.Combine(new[] { first, second }));

            StringAssert.Contains("supply the " + what, exception.Message);
        }

        [TestCase("playRoute")]
        [TestCase("initialRoute")]
        [TestCase("splashScene")]
        [TestCase("startupLoadingScene")]
        [TestCase("navigationLoadingScene")]
        public void Combine_WhenTemplatesAndAGameReplaceTheSameDefault_UsesTheGames(string field)
        {
            UnityEngine.Object own = CreateReplacement(field, "game");
            GameFeatureSet firstTemplate = CreateSet("a-template", field, CreateReplacement(field, "first"));
            GameFeatureSet secondTemplate = CreateSet("b-template", field, CreateReplacement(field, "second"));
            GameFeatureSet game = CreateSet("c-game", field, own);
            SetLayer(firstTemplate, GameFeatureLayer.Template);
            SetLayer(secondTemplate, GameFeatureLayer.Template);

            GameFeatureContent content = GameFeatureContent.Combine(new[] { firstTemplate, game, secondTemplate });

            Assert.That(ReadReplacement(content, field), Is.SameAs(own));
        }

        [Test]
        public void Combine_RunsAnExampleOnlyWhileNoGameFeatureSetIsLoaded()
        {
            UnityEngine.Object sample = CreateReplacement("playRoute", "sample");
            GameFeatureSet example = CreateSet("a-example", "playRoute", sample);
            SetLayer(example, GameFeatureLayer.Example);
            UnityEngine.Object own = CreateReplacement("initialRoute", "game");
            GameFeatureSet game = CreateSet("b-game", "initialRoute", own);

            Assert.That(ReadReplacement(GameFeatureContent.Combine(new[] { example }), "playRoute"),
                Is.SameAs(sample), "the template's own repository runs its example");
            GameFeatureContent withGame = GameFeatureContent.Combine(new[] { example, game });
            Assert.That(ReadReplacement(withGame, "playRoute"), Is.Null, "a game runs only what it copied");
            Assert.That(ReadReplacement(withGame, "initialRoute"), Is.SameAs(own));
        }

        [Test]
        public void Combine_WithASplashScene_ExposesItAsTheReplacement()
        {
            GameScene splash = CreateScene("game-splash");

            GameFeatureContent content = GameFeatureContent.Combine(new[] { CreateSet("game", "splashScene", splash) });

            Assert.That(content.SplashScene, Is.SameAs(splash));
            Assert.That(GameFeatureContent.Combine(new GameFeatureSet[0]).SplashScene, Is.Null);
        }

        [Test]
        public void Combine_WithASuppliedConfig_UsesItOnlyForThatType()
        {
            GameRuntimeConfig own = Create<GameRuntimeConfig>();
            GameRuntimeConfig supplied = Create<GameRuntimeConfig>();
            GameScene ownScene = CreateScene("own");
            GameFeatureSet featureSet = CreateSet("game", null, null);
            SetArray(featureSet, "configs", supplied);

            GameConfigOverrides overrides = GameFeatureContent.Combine(new[] { featureSet }).ConfigOverrides;

            Assert.That(overrides.Resolve(own), Is.SameAs(supplied));
            Assert.That(overrides.Resolve(ownScene), Is.SameAs(ownScene), "A type no set supplies keeps its own.");
        }

        [Test]
        public void Combine_WhenTwoSetsSupplyTheSameConfigType_Throws()
        {
            GameFeatureSet first = CreateSet("a", null, null);
            GameFeatureSet second = CreateSet("b", null, null);
            SetArray(first, "configs", Create<GameRuntimeConfig>());
            SetArray(second, "configs", Create<GameRuntimeConfig>());

            InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() =>
                GameFeatureContent.Combine(new[] { first, second }));

            StringAssert.Contains("two configs of type 'GameRuntimeConfig'", exception.Message);
        }

        // A game built on a template replaces the template's SDK configs with its own.
        [Test]
        public void Combine_WhenATemplateAndAGameSupplyTheSameConfigType_UsesTheGames()
        {
            GameRuntimeConfig templates = Create<GameRuntimeConfig>();
            GameRuntimeConfig games = Create<GameRuntimeConfig>();
            GameFeatureSet template = CreateSet("a-template", null, null);
            GameFeatureSet game = CreateSet("b-game", null, null);
            SetLayer(template, GameFeatureLayer.Template);
            SetArray(template, "configs", templates);
            SetArray(game, "configs", games);

            GameConfigOverrides overrides = GameFeatureContent.Combine(new[] { template, game }).ConfigOverrides;

            Assert.That(overrides.Resolve(Create<GameRuntimeConfig>()), Is.SameAs(games));
            Assert.That(overrides.Configs, Has.No.Member(templates));
        }

        // A template's example runs on the template the way a game does: its configs replace the template's.
        [Test]
        public void Combine_WhenATemplateAndItsExampleSupplyTheSameConfigType_UsesTheExamples()
        {
            GameRuntimeConfig templates = Create<GameRuntimeConfig>();
            GameRuntimeConfig examples = Create<GameRuntimeConfig>();
            GameFeatureSet template = CreateSet("a-template", null, null);
            GameFeatureSet example = CreateSet("z-example", null, null);
            SetLayer(template, GameFeatureLayer.Template);
            SetLayer(example, GameFeatureLayer.Example);
            SetArray(template, "configs", templates);
            SetArray(example, "configs", examples);

            GameConfigOverrides overrides = GameFeatureContent.Combine(new[] { template, example }).ConfigOverrides;

            Assert.That(overrides.Resolve(Create<GameRuntimeConfig>()), Is.SameAs(examples));
            Assert.That(overrides.Configs, Has.No.Member(templates));
        }

        // A game's composite analytics provider over a template's Firebase one: sibling types, so neither replaces the
        // other, and the game's one wins even when the template's feature set sorts first.
        [Test]
        public void Combine_WhenATemplateAndAGameSupplySiblingConfigTypes_ResolvesTheGames()
        {
            var templates = ScriptableObject.CreateInstance<TemplateSlotConfig>();
            var games = ScriptableObject.CreateInstance<GameSlotConfig>();
            _created.Add(templates);
            _created.Add(games);
            GameFeatureSet template = CreateSet("a-template", null, null);
            GameFeatureSet game = CreateSet("b-game", null, null);
            SetLayer(template, GameFeatureLayer.Template);
            SetArray(template, "configs", templates);
            SetArray(game, "configs", games);

            GameConfigOverrides overrides = GameFeatureContent.Combine(new[] { template, game }).ConfigOverrides;

            Assert.That(overrides.Resolve<SlotConfig>(null), Is.SameAs(games));
        }

        // A Firebase provider and a composite provider in one game feature set: sibling types of one layer, so the
        // one used would follow list order. Resolving their shared type names both instead.
        [Test]
        public void Resolve_WhenOneLayerSuppliesTwoSiblingConfigs_Throws()
        {
            var first = ScriptableObject.CreateInstance<TemplateSlotConfig>();
            var second = ScriptableObject.CreateInstance<GameSlotConfig>();
            _created.Add(first);
            _created.Add(second);
            GameFeatureSet game = CreateSet("a-game", null, null);
            SetArray(game, "configs", first, second);

            GameConfigOverrides overrides = GameFeatureContent.Combine(new[] { game }).ConfigOverrides;

            Assert.Throws<InvalidOperationException>(() => overrides.Resolve<SlotConfig>(null));
            Assert.That(overrides.Resolve<TemplateSlotConfig>(null), Is.SameAs(first),
                "an exact type is not ambiguous");
        }

        public abstract class SlotConfig : ScriptableObject
        {
        }

        public sealed class TemplateSlotConfig : SlotConfig
        {
        }

        public sealed class GameSlotConfig : SlotConfig
        {
        }

        [Test]
        public void Combine_WhenTwoTemplatesSupplyTheSameConfigType_Throws()
        {
            GameFeatureSet first = CreateSet("a", null, null);
            GameFeatureSet second = CreateSet("b", null, null);
            SetLayer(first, GameFeatureLayer.Template);
            SetLayer(second, GameFeatureLayer.Template);
            SetArray(first, "configs", Create<GameRuntimeConfig>());
            SetArray(second, "configs", Create<GameRuntimeConfig>());

            Assert.Throws<InvalidOperationException>(() => GameFeatureContent.Combine(new[] { first, second }));
        }

        [Test]
        public void Combine_WithPopupCatalogsForAScene_GivesThemOnlyToThatScene()
        {
            GameScene gameplay = CreateScene("Gameplay");
            UINavigationCatalog first = Create<UINavigationCatalog>();
            UINavigationCatalog second = Create<UINavigationCatalog>();
            GameFeatureSet a = CreateSet("a", null, null);
            GameFeatureSet b = CreateSet("b", null, null);
            SetPopupCatalogs(a, gameplay, first);
            SetPopupCatalogs(b, gameplay, second);

            GamePopupCatalogs catalogs = GameFeatureContent.Combine(new[] { b, a }).PopupCatalogs;

            Assert.That(catalogs.GetCatalogs("Gameplay"), Is.EqualTo(new[] { first, second }), "In feature set order.");
            Assert.That(catalogs.GetCatalogs("Menu"), Is.Empty);
        }

        [Test]
        public void Combine_WhenPopupCatalogsHaveNoScene_Throws()
        {
            GameFeatureSet featureSet = CreateSet("game", null, null);
            SetPopupCatalogs(featureSet, null, Create<UINavigationCatalog>());

            InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() =>
                GameFeatureContent.Combine(new[] { featureSet }));

            StringAssert.Contains("'game' adds popup catalogs without a scene", exception.Message);
        }

        [Test]
        public void SceneCatalog_WhenExtendedWithARepeatedScene_Throws()
        {
            SceneCatalog shell = AssetDatabase.LoadAssetAtPath<SceneCatalog>(
                "Assets/Game/Shell/Shared/Configs/SceneCatalog.asset");

            Assert.Throws<InvalidOperationException>(() => shell.CreateExtended(new[] { shell.Scenes[0] }));
        }

        [Test]
        public void LocalizationMerge_AddsEntriesAndRejectsRepeatedKeys()
        {
            LocalizationTable[] shell =
            {
                new LocalizationTable("en", new Dictionary<string, string> { ["ui.test.shell"] = "Shell" })
            };
            LocalizationConfig added = CreateLocalization(true, "ui.test.added", "Added");
            LocalizationConfig repeated = CreateLocalization(true, "ui.test.shell", "Again");

            IReadOnlyList<LocalizationTable> merged = LocalizationTableMerge.Merge(shell, new[] { added });

            Assert.That(merged.Single().Entries.Keys, Is.EquivalentTo(new[] { "ui.test.shell", "ui.test.added" }));
            Assert.Throws<InvalidOperationException>(() => LocalizationTableMerge.Merge(shell, new[] { repeated }));
        }

        private static ApplicationRoutingConfig LoadRouting()
        {
            return AssetDatabase.LoadAssetAtPath<ApplicationRoutingConfig>(RoutingPath);
        }

        private GameFeatureSet CreateSet(string name, string referenceField, UnityEngine.Object value)
        {
            GameFeatureSet featureSet = Create<GameFeatureSet>();
            featureSet.name = name;
            if (referenceField != null)
            {
                using (var serialized = new SerializedObject(featureSet))
                {
                    serialized.FindProperty(referenceField).objectReferenceValue = value;
                    serialized.ApplyModifiedPropertiesWithoutUndo();
                }
            }

            return featureSet;
        }

        private UnityEngine.Object CreateReplacement(string field, string id) =>
            field == "playRoute" || field == "initialRoute" ? CreateRoute(id) : (UnityEngine.Object)CreateScene(id);

        private static UnityEngine.Object ReadReplacement(GameFeatureContent content, string field)
        {
            switch (field)
            {
                case "playRoute": return content.PlayRoute;
                case "initialRoute": return content.InitialRoute;
                case "splashScene": return content.SplashScene;
                case "startupLoadingScene": return content.StartupLoadingScene;
                default: return content.NavigationLoadingScene;
            }
        }

        private GameScene CreateScene(string id)
        {
            GameScene scene = Create<GameScene>();
            using (var serialized = new SerializedObject(scene))
            {
                serialized.FindProperty("id").stringValue = id;
                serialized.FindProperty("address").stringValue = id;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }

            return scene;
        }

        private ApplicationRoute CreateRoute(string id)
        {
            GameScene scene = CreateScene(id);
            ApplicationRoute route = Create<ApplicationRoute>();
            using (var serialized = new SerializedObject(route))
            {
                serialized.FindProperty("id").stringValue = id;
                serialized.FindProperty("scene").objectReferenceValue = scene;
                serialized.FindProperty("loadingMessageKey").stringValue = "ui.test.loading";
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }

            return route;
        }

        private LocalizationConfig CreateLocalization(bool extension, string key, string value)
        {
            LocalizationConfig config = Create<LocalizationConfig>();
            JsonUtility.FromJsonOverwrite(
                "{\"extendsAnotherConfig\":" + (extension ? "true" : "false") +
                ",\"tables\":[{\"locale\":\"en\",\"entries\":[{\"key\":\"" + key + "\",\"value\":\"" + value +
                "\"}]}]}", config);
            return config;
        }

        private static void SetPopupCatalogs(GameFeatureSet owner, GameScene scene, UINavigationCatalog catalog)
        {
            using (var serialized = new SerializedObject(owner))
            {
                SerializedProperty entries = serialized.FindProperty("popupCatalogs");
                entries.arraySize = 1;
                SerializedProperty entry = entries.GetArrayElementAtIndex(0);
                entry.FindPropertyRelative("scene").objectReferenceValue = scene;
                SerializedProperty catalogs = entry.FindPropertyRelative("catalogs");
                catalogs.arraySize = 1;
                catalogs.GetArrayElementAtIndex(0).objectReferenceValue = catalog;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static void SetLayer(GameFeatureSet owner, GameFeatureLayer layer)
        {
            using (var serialized = new SerializedObject(owner))
            {
                serialized.FindProperty("layer").enumValueIndex = (int)layer;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static void SetArray(UnityEngine.Object owner, string field, params UnityEngine.Object[] values)
        {
            using (var serialized = new SerializedObject(owner))
            {
                SerializedProperty array = serialized.FindProperty(field);
                array.arraySize = values.Length;
                for (int index = 0; index < values.Length; index++)
                {
                    array.GetArrayElementAtIndex(index).objectReferenceValue = values[index];
                }

                serialized.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private T Create<T>() where T : ScriptableObject
        {
            T created = ScriptableObject.CreateInstance<T>();
            _created.Add(created);
            return created;
        }
    }
}
