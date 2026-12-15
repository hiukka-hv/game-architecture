using Game.Tests.Samples;
using System;
using Game.ApplicationRouting;
using NUnit.Framework;
using UnityEditor;
using UnityArchitect.Platforms.Unity.Scene;

namespace Game.Tests.ApplicationRouting
{
    public sealed class ApplicationRoutingConfigTests
    {
        private const string ConfigPath =
            "Assets/Game/Shell/Shared/Configs/Flow/ApplicationRoutingConfig.asset";

        [Test]
        public void ProjectConfig_WhenImported_IsValidAndUsesDirectRoutes()
        {
            ApplicationRoutingConfig config = AssetDatabase.LoadAssetAtPath<ApplicationRoutingConfig>(ConfigPath);

            Assert.That(config, Is.Not.Null);
            Assert.DoesNotThrow(config.Validate);
            Assert.That(config.InitialRoute.Id, Is.EqualTo("menu"));
            Assert.That(config.StartupLoadingScene.Id, Is.EqualTo("loading"));
            Assert.That(config.GetRoutes(), Has.Count.EqualTo(1));
            Assert.That(config.Contains(config.InitialRoute), Is.True);
            Assert.That(config.ScaleNavigationSceneProgress(1f), Is.EqualTo(0.65f).Within(0.0001f));
            Assert.That(config.NavigationPreparationCompleteProgress, Is.EqualTo(0.85f).Within(0.0001f));
            Assert.That(config.PlayRoute, Is.Null, "The shell alone has nowhere to play.");
        }

        [Test]
        public void GetRoutes_ReturnsSnapshotInsteadOfSerializedArray()
        {
            ApplicationRoutingConfig config = AssetDatabase.LoadAssetAtPath<ApplicationRoutingConfig>(ConfigPath);

            ApplicationRoute first = config.GetRoutes()[0];
            ApplicationRoute secondRead = config.GetRoutes()[0];

            Assert.That(secondRead, Is.SameAs(first));
            Assert.That(config.GetRoutes(), Is.Not.SameAs(config.GetRoutes()));
        }

        [TestCase("Menu")]
        [TestCase("menu route")]
        [TestCase("/menu")]
        [TestCase("menu/")]
        [TestCase("menu//settings")]
        [TestCase("menu--settings")]
        public void RouteValidate_WhenIdIsNotStablePath_Throws(string invalidId)
        {
            ApplicationRoutingConfig config = AssetDatabase.LoadAssetAtPath<ApplicationRoutingConfig>(ConfigPath);
            ApplicationRoute route = UnityEngine.Object.Instantiate(config.InitialRoute);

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
            ApplicationRoutingConfig config = AssetDatabase.LoadAssetAtPath<ApplicationRoutingConfig>(ConfigPath);
            ApplicationRoute route = UnityEngine.Object.Instantiate(config.InitialRoute);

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
            ApplicationRoutingConfig projectConfig = AssetDatabase.LoadAssetAtPath<ApplicationRoutingConfig>(ConfigPath);
            ApplicationRoutingConfig config = UnityEngine.Object.Instantiate(projectConfig);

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

        [TestCase(false)]
        [TestCase(true)]
        public void ResolveNavigationLoadingScene_WhenPairIsOverridden_LeavesReverseDefault(bool hasScene)
        {
            ApplicationRoutingConfig config = CloneWithoutOverrides(SampleRouting.Load());
            GameScene custom = UnityEngine.Object.Instantiate(config.NavigationLoadingScene);
            try
            {
                using (SerializedObject serialized = new SerializedObject(custom))
                {
                    serialized.FindProperty("id").stringValue = "custom-navigation";
                    serialized.ApplyModifiedPropertiesWithoutUndo();
                }
                ApplicationRoute from = config.GetRoutes()[0];
                ApplicationRoute to = config.GetRoutes()[1];
                Assert.That(config.ResolveNavigationLoadingScene(from, to),
                    Is.SameAs(config.NavigationLoadingScene));
                GameScene expected = hasScene ? custom : null;
                SetOverride(config, from, to, expected);
                Assert.DoesNotThrow(config.Validate);
                Assert.That(config.ResolveNavigationLoadingScene(from, to), Is.SameAs(expected));
                Assert.That(config.ResolveNavigationLoadingScene(to, from), Is.SameAs(config.NavigationLoadingScene));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(custom);
                UnityEngine.Object.DestroyImmediate(config);
            }
        }

        [Test]
        public void ResolveTransitionTiming_UsesThePairsOwnTimesOnlyWhenCustomTimingIsOn()
        {
            ApplicationRoutingConfig config = CloneWithoutOverrides(SampleRouting.Load());
            try
            {
                ApplicationRoute from = config.GetRoutes()[0];
                ApplicationRoute to = config.GetRoutes()[1];
                SetOverride(config, from, to, null);
                Assert.That(config.ResolveTransitionTiming(from, to, 0.25f, 0.35f), Is.EqualTo((0.25f, 0.35f)));

                SetTiming(config, 0, 0.6f, 0f);
                Assert.DoesNotThrow(config.Validate);
                Assert.That(config.ResolveTransitionTiming(from, to, 0.25f, 0.35f), Is.EqualTo((0.6f, 0f)));
                Assert.That(config.ResolveTransitionTiming(to, from, 0.25f, 0.35f), Is.EqualTo((0.25f, 0.35f)),
                    "the return trip keeps the Transition Config's times");
                Assert.That(config.ResolveNavigationLoadingScene(from, to), Is.Null,
                    "a listed pair still chooses its own loading scene");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(config);
            }
        }

        [TestCase("duplicate")]
        [TestCase("negative-timing")]
        [TestCase("self")]
        [TestCase("missing-route")]
        [TestCase("route-scene")]
        [TestCase("startup-scene")]
        public void Validate_WhenOverrideIsInvalid_RejectsIt(string defect)
        {
            ApplicationRoutingConfig config = CloneWithoutOverrides(SampleRouting.Load());
            try
            {
                ApplicationRoute from = config.GetRoutes()[0];
                ApplicationRoute to = config.GetRoutes()[1];
                GameScene scene = defect == "route-scene" ? to.Scene :
                    defect == "startup-scene" ? config.StartupLoadingScene : null;
                SetOverride(config, defect == "missing-route" ? null : from,
                    defect == "self" ? from : to, scene);
                if (defect == "duplicate")
                {
                    SetOverride(config, from, to, null);
                    SetOverride(config, from, to, null, 1);
                }
                if (defect == "negative-timing")
                {
                    SetTiming(config, 0, -0.1f, 0.35f);
                }
                Assert.Throws<InvalidOperationException>(config.Validate);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(config);
            }
        }

        internal static ApplicationRoutingConfig CloneWithoutOverrides(ApplicationRoutingConfig source)
        {
            ApplicationRoutingConfig clone = UnityEngine.Object.Instantiate(source);
            using (SerializedObject serialized = new SerializedObject(clone))
            {
                serialized.FindProperty("routeOverrides").arraySize = 0;
                serialized.FindProperty("navigationLoadingScene").objectReferenceValue =
                    AssetDatabase.LoadAssetAtPath<GameScene>(
                        "Assets/Game/Shell/Loading/Configs/NavigationLoadingScene.asset");
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }
            return clone;
        }

        internal static void SetOverride(ApplicationRoutingConfig config,
            ApplicationRoute from, ApplicationRoute to,
            GameScene scene, int index = 0)
        {
            using (SerializedObject serialized = new SerializedObject(config))
            {
                SerializedProperty entries = serialized.FindProperty("routeOverrides");
                entries.arraySize = Math.Max(entries.arraySize, index + 1);
                SerializedProperty entry = entries.GetArrayElementAtIndex(index);
                entry.FindPropertyRelative("fromRoute").objectReferenceValue = from;
                entry.FindPropertyRelative("toRoute").objectReferenceValue = to;
                entry.FindPropertyRelative("loadingScene").objectReferenceValue = scene;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        internal static void SetTiming(ApplicationRoutingConfig config, int index, float cover, float reveal)
        {
            using (SerializedObject serialized = new SerializedObject(config))
            {
                SerializedProperty entry = serialized.FindProperty("routeOverrides").GetArrayElementAtIndex(index);
                entry.FindPropertyRelative("customTiming").boolValue = true;
                entry.FindPropertyRelative("coverDuration").floatValue = cover;
                entry.FindPropertyRelative("revealDuration").floatValue = reveal;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static void SetRouteId(ApplicationRoute route, string value)
        {
            SerializedObject serialized = new SerializedObject(route);
            serialized.FindProperty("id").stringValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
