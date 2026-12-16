using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;
using Game.Configuration;
using UnityArchitect.Platforms.Unity.Bootstrap;

namespace Game.Bootstrap.Tests
{
    /// <summary>A game's installer replaces a core or template service after every installer has installed.</summary>
    public sealed class GameServiceReplacementTests
    {
        private readonly List<UnityEngine.Object> _created = new List<UnityEngine.Object>();

        [TearDown]
        public void DestroyCreated()
        {
            foreach (UnityEngine.Object created in _created)
            {
                UnityEngine.Object.DestroyImmediate(created);
            }

            _created.Clear();
        }

        [Test]
        public void Install_WithAGameInstallerThatReplacesAService_ResolvesTheGamesService()
        {
            ApplicationBuilder builder = Install(GameFeatureLayer.Game);

            using (IApplication application = builder.Build())
            {
                Assert.That(application.Services.GetRequiredService<IRule>().Name, Is.EqualTo("game"));
            }
        }

        [Test]
        public void Install_WhenATemplateInstallerReplacesAService_Throws()
        {
            InvalidOperationException error =
                Assert.Throws<InvalidOperationException>(() => Install(GameFeatureLayer.Template));

            StringAssert.Contains("only a game may replace", error.Message);
        }

        private ApplicationBuilder Install(GameFeatureLayer layer)
        {
            var rootObject = new GameObject("Root");
            _created.Add(rootObject);
            var root = rootObject.AddComponent<GameApplicationCompositionRoot>();
            rootObject.AddComponent<TemplateRuleInstaller>();
            using (var serialized = new SerializedObject(root))
            {
                serialized.FindProperty("gameRuntimeConfig").objectReferenceValue =
                    AssetDatabase.LoadAssetAtPath<GameRuntimeConfig>(
                        "Assets/Game/Shell/Shared/Configs/GameRuntimeConfig.asset");
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }

            var installers = new GameObject("GameInstallers");
            _created.Add(installers);
            installers.AddComponent<GameRuleInstaller>();
            var featureSet = ScriptableObject.CreateInstance<GameFeatureSet>();
            _created.Add(featureSet);
            using (var serialized = new SerializedObject(featureSet))
            {
                serialized.FindProperty("layer").enumValueIndex = (int)layer;
                serialized.FindProperty("installers").objectReferenceValue = installers;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }

            root.UseFeatureSets(featureSet);
            var builder = new ApplicationBuilder();
            root.Install(builder, new UnityApplicationContext(rootObject, rootObject.transform, true));
            return builder;
        }

        private interface IRule
        {
            string Name { get; }
        }

        private sealed class Rule : IRule
        {
            public Rule(string name)
            {
                Name = name;
            }

            public string Name { get; }
        }

        private sealed class TemplateRuleInstaller : GameFeatureInstaller
        {
            protected override void InstallFeature(ApplicationBuilder builder, UnityApplicationContext context)
            {
                builder.Services.AddSingleton<IRule>(new Rule("template"));
            }
        }

        private sealed class GameRuleInstaller : GameFeatureInstaller
        {
            protected override void InstallFeature(ApplicationBuilder builder, UnityApplicationContext context)
            {
            }

            protected override void ReplaceServices(ApplicationBuilder builder, UnityApplicationContext context)
            {
                builder.Services.ReplaceSingleton<IRule>(new Rule("game"));
            }
        }
    }
}
