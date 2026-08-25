using Game.ApplicationRouting;
using NUnit.Framework;
using UnityEditor;

namespace Game.Tests.ApplicationRouting
{
    public sealed class ApplicationRoutingConfigTests
    {
        private const string ConfigPath =
            "Assets/Game/Configs/Flow/ApplicationRoutingConfig.asset";

        [Test]
        public void ProjectConfig_WhenImported_IsValidAndUsesDirectReferences()
        {
            ApplicationRoutingConfig config =
                AssetDatabase.LoadAssetAtPath<ApplicationRoutingConfig>(
                    ConfigPath);

            Assert.That(config, Is.Not.Null);
            Assert.DoesNotThrow(config.Validate);
            Assert.That(config.InitialRoute.Id, Is.EqualTo("menu"));
            Assert.That(config.StartupLoadingScene.Id, Is.EqualTo("loading"));
            Assert.That(
                config.NavigationLoadingScene.Id,
                Is.EqualTo("navigation-loading"));
            Assert.That(config.GetRoutes(), Has.Count.EqualTo(2));
            Assert.That(config.Contains(config.InitialRoute), Is.True);
            Assert.That(
                config.GetRoutes(),
                Has.Exactly(1).Matches<ApplicationRoute>(
                    route => route.Id == "gameplay"));
        }

        [Test]
        public void GetRoutes_ReturnsSnapshotInsteadOfSerializedArray()
        {
            ApplicationRoutingConfig config =
                AssetDatabase.LoadAssetAtPath<ApplicationRoutingConfig>(
                    ConfigPath);

            ApplicationRoute first = config.GetRoutes()[0];
            ApplicationRoute secondRead = config.GetRoutes()[0];

            Assert.That(secondRead, Is.SameAs(first));
            Assert.That(
                config.GetRoutes(),
                Is.Not.SameAs(config.GetRoutes()));
        }
    }
}
