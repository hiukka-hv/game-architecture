using System;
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
        public void ProjectConfig_WhenImported_IsValidAndUsesDirectRoutes()
        {
            ApplicationRoutingConfig config =
                AssetDatabase.LoadAssetAtPath<ApplicationRoutingConfig>(
                    ConfigPath);

            Assert.That(config, Is.Not.Null);
            Assert.DoesNotThrow(config.Validate);
            Assert.That(config.InitialRoute.Id, Is.EqualTo("menu"));
            Assert.That(config.StartupLoadingScene.Id, Is.EqualTo("loading"));
            Assert.That(config.GetRoutes(), Has.Count.EqualTo(2));
            Assert.That(config.Contains(config.InitialRoute), Is.True);
            Assert.That(
                config.ScaleNavigationSceneProgress(1f),
                Is.EqualTo(0.65f).Within(0.0001f));
            Assert.That(
                config.NavigationPreparationCompleteProgress,
                Is.EqualTo(0.85f).Within(0.0001f));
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

        [TestCase("Menu")]
        [TestCase("menu route")]
        [TestCase("/menu")]
        [TestCase("menu/")]
        [TestCase("menu//settings")]
        [TestCase("menu--settings")]
        public void RouteValidate_WhenIdIsNotStablePath_Throws(
            string invalidId)
        {
            ApplicationRoutingConfig config =
                AssetDatabase.LoadAssetAtPath<ApplicationRoutingConfig>(
                    ConfigPath);
            ApplicationRoute route =
                UnityEngine.Object.Instantiate(config.InitialRoute);

            try
            {
                SetRouteId(route, invalidId);

                Assert.Throws<InvalidOperationException>(route.Validate);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(route);
            }
        }

        [Test]
        public void RouteValidate_WhenIdIsHierarchicalStablePath_IsValid()
        {
            ApplicationRoutingConfig config =
                AssetDatabase.LoadAssetAtPath<ApplicationRoutingConfig>(
                    ConfigPath);
            ApplicationRoute route =
                UnityEngine.Object.Instantiate(config.InitialRoute);

            try
            {
                SetRouteId(route, "mode/puzzle-daily");

                Assert.DoesNotThrow(route.Validate);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(route);
            }
        }

        [Test]
        public void Validate_WhenProgressWeightIsNotPositive_Throws()
        {
            ApplicationRoutingConfig projectConfig =
                AssetDatabase.LoadAssetAtPath<ApplicationRoutingConfig>(
                    ConfigPath);
            ApplicationRoutingConfig config =
                UnityEngine.Object.Instantiate(projectConfig);

            try
            {
                SerializedObject serialized = new SerializedObject(config);
                serialized.FindProperty("sceneLoadProgressWeight")
                    .floatValue = 0f;
                serialized.ApplyModifiedPropertiesWithoutUndo();

                Assert.Throws<InvalidOperationException>(config.Validate);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(config);
            }
        }

        private static void SetRouteId(
            ApplicationRoute route,
            string value)
        {
            SerializedObject serialized = new SerializedObject(route);
            serialized.FindProperty("id").stringValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
