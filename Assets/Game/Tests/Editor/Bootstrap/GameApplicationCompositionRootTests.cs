using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Game.ApplicationRouting;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.GameFlow;
using UnityArchitect.Platforms.Unity.Bootstrap;
using UnityArchitect.Platforms.Unity.Pooling;
using UnityArchitect.Systems.Scene;
using UnityScene = UnityEngine.SceneManagement.Scene;

namespace Game.Bootstrap.Tests
{
    public sealed class GameApplicationCompositionRootTests
    {
        private const string BootstrapScenePath =
            "Assets/Game/Scenes/Application/Bootstrap.unity";

        private GameObject _rootObject;

        [SetUp]
        public void SetUp()
        {
            RecordingFeatureInstaller.Calls.Clear();
        }

        [TearDown]
        public void TearDown()
        {
            if (_rootObject != null)
            {
                UnityEngine.Object.DestroyImmediate(_rootObject);
                _rootObject = null;
            }
        }

        [Test]
        public void Install_WhenHierarchyOrderIsReversed_UsesDeclaredOrder()
        {
            GameApplicationCompositionRoot root = CreateRoot();
            _rootObject.AddComponent<FinalFeatureInstaller>();
            _rootObject.AddComponent<MiddleFeatureInstaller>();
            _rootObject.AddComponent<FirstFeatureInstaller>();

            root.Install(
                new ApplicationBuilder(),
                CreateContext());

            Assert.That(
                RecordingFeatureInstaller.Calls,
                Is.EqualTo(
                    new[]
                    {
                        nameof(FirstFeatureInstaller),
                        nameof(MiddleFeatureInstaller),
                        nameof(FinalFeatureInstaller)
                    }));
        }

        [Test]
        public void BootstrapScene_WhenValidated_UsesOneRootAndStartupOwner()
        {
            UnityScene scene =
                EditorSceneManager.OpenPreviewScene(BootstrapScenePath);

            try
            {
                GameObject[] sceneRoots = scene.GetRootGameObjects();
                List<UnityApplicationBootstrap> bootstraps =
                    new List<UnityApplicationBootstrap>();
                List<GameApplicationCompositionRoot> compositionRoots =
                    new List<GameApplicationCompositionRoot>();
                List<IUnityApplicationStartConsumer> startupOwners =
                    new List<IUnityApplicationStartConsumer>();
                List<LocalizationFeatureInstaller> localizationInstallers =
                    new List<LocalizationFeatureInstaller>();

                Assert.That(sceneRoots, Has.Length.EqualTo(1));
                Transform hierarchyRoot = sceneRoots[0].transform;
                Assert.That(
                    hierarchyRoot.name,
                    Is.EqualTo("BootstrapSceneRoot"));
                Assert.That(hierarchyRoot.childCount, Is.EqualTo(5));

                Transform coreFeatures =
                    hierarchyRoot.Find("CoreFeatures");
                Transform applicationFeatures =
                    hierarchyRoot.Find("ApplicationFeatures");
                Transform gameFeatures =
                    hierarchyRoot.Find("GameFeatures");
                Transform developmentFeatures =
                    hierarchyRoot.Find("DevelopmentFeatures");
                Transform scenePresentation =
                    hierarchyRoot.Find("ScenePresentation");

                Assert.That(coreFeatures, Is.Not.Null);
                Assert.That(applicationFeatures, Is.Not.Null);
                Assert.That(gameFeatures, Is.Not.Null);
                Assert.That(developmentFeatures, Is.Not.Null);
                Assert.That(scenePresentation, Is.Not.Null);
                Assert.That(
                    gameFeatures.GetComponent<GameplayFeatureInstaller>(),
                    Is.Not.Null);
                Assert.That(
                    applicationFeatures.GetComponent<
                        ApplicationRoutingFeatureInstaller>(),
                    Is.Not.Null);
                Assert.That(
                    scenePresentation.Find("Main Camera"),
                    Is.Not.Null);
                Assert.That(
                    scenePresentation.Find("TransitionCanvas"),
                    Is.Not.Null);

                for (int index = 0;
                     index < sceneRoots.Length;
                     index++)
                {
                    bootstraps.AddRange(
                        sceneRoots[index].GetComponentsInChildren<
                            UnityApplicationBootstrap>(true));
                    compositionRoots.AddRange(
                        sceneRoots[index].GetComponentsInChildren<
                            GameApplicationCompositionRoot>(true));
                    localizationInstallers.AddRange(
                        sceneRoots[index].GetComponentsInChildren<
                            LocalizationFeatureInstaller>(true));

                    MonoBehaviour[] behaviours =
                        sceneRoots[index].GetComponentsInChildren<
                            MonoBehaviour>(true);

                    for (int behaviourIndex = 0;
                         behaviourIndex < behaviours.Length;
                         behaviourIndex++)
                    {
                        if (behaviours[behaviourIndex] is
                            IUnityApplicationStartConsumer startupOwner)
                        {
                            startupOwners.Add(startupOwner);
                        }
                    }
                }

                Assert.That(bootstraps, Has.Count.EqualTo(1));
                Assert.That(compositionRoots, Has.Count.EqualTo(1));
                Assert.That(startupOwners, Has.Count.EqualTo(1));
                Assert.That(localizationInstallers, Has.Count.EqualTo(1));
                Assert.That(startupOwners[0], Is.TypeOf<GameFlowRunner>());
                SerializedObject localization =
                    new SerializedObject(localizationInstallers[0]);
                Assert.That(
                    localization.FindProperty("localizationConfig")
                        .objectReferenceValue,
                    Is.Not.Null);

                bootstraps[0].ValidateComposition();
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        [Test]
        public void Install_WhenDependencyIsMissing_FailsBeforeInstalling()
        {
            GameApplicationCompositionRoot root = CreateRoot();
            _rootObject.AddComponent<MiddleFeatureInstaller>();

            InvalidOperationException exception =
                Assert.Throws<InvalidOperationException>(
                    () => root.Install(
                        new ApplicationBuilder(),
                        CreateContext()));

            StringAssert.Contains("missing feature installer", exception.Message);
            Assert.That(RecordingFeatureInstaller.Calls, Is.Empty);
        }

        [Test]
        public void Install_WhenDependencyCycleExists_FailsBeforeInstalling()
        {
            GameApplicationCompositionRoot root = CreateRoot();
            _rootObject.AddComponent<CycleFirstFeatureInstaller>();
            _rootObject.AddComponent<CycleSecondFeatureInstaller>();

            InvalidOperationException exception =
                Assert.Throws<InvalidOperationException>(
                    () => root.Install(
                        new ApplicationBuilder(),
                        CreateContext()));

            StringAssert.Contains("contains a cycle", exception.Message);
            Assert.That(RecordingFeatureInstaller.Calls, Is.Empty);
        }

        [Test]
        public void Install_WhenFeatureTypeIsDuplicated_FailsBeforeInstalling()
        {
            GameApplicationCompositionRoot root = CreateRoot();
            _rootObject.AddComponent<FirstFeatureInstaller>();
            _rootObject.AddComponent<FirstFeatureInstaller>();

            InvalidOperationException exception =
                Assert.Throws<InvalidOperationException>(
                    () => root.Install(
                        new ApplicationBuilder(),
                        CreateContext()));

            StringAssert.Contains("more than one", exception.Message);
            Assert.That(RecordingFeatureInstaller.Calls, Is.Empty);
        }

        [Test]
        public async Task BootstrapComposition_WhenBuilt_StopsRoutesBeforeSceneAndPool()
        {
            UnityScene scene = EditorSceneManager.OpenPreviewScene(BootstrapScenePath);
            try
            {
                GameObject sceneRoot = scene.GetRootGameObjects()[0];
                GameApplicationCompositionRoot root =
                    sceneRoot.GetComponentInChildren<GameApplicationCompositionRoot>(true);
                UnityApplicationContext context =
                    new UnityApplicationContext(sceneRoot, sceneRoot.transform, true);
                ApplicationBuilder builder = new ApplicationBuilder();
                builder.Services.AddSingleton(context);
                root.Install(builder, context);

                using (IApplication application = builder.Build())
                {
                    IReadOnlyList<IApplicationShutdownHandler> handlers =
                        application.Services.GetServices<IApplicationShutdownHandler>();
                    List<IApplicationShutdownHandler> shutdownOrder =
                        new List<IApplicationShutdownHandler>();
                    for (int index = handlers.Count - 1; index >= 0; index--)
                    {
                        shutdownOrder.Add(handlers[index]);
                    }

                    IApplicationShutdownHandler routing =
                        application.Services.GetRequiredService<IApplicationRouteNavigator>()
                            as IApplicationShutdownHandler;
                    IApplicationShutdownHandler scenes =
                        application.Services.GetRequiredService<ISceneService>()
                            as IApplicationShutdownHandler;
                    IApplicationShutdownHandler pool =
                        application.Services.GetRequiredService<IUnityGameObjectPoolService>()
                            as IApplicationShutdownHandler;
                    Assert.That(routing, Is.Not.Null);
                    Assert.That(scenes, Is.Not.Null);
                    Assert.That(pool, Is.Not.Null);
                    int routeIndex = shutdownOrder.IndexOf(routing);
                    int sceneIndex = shutdownOrder.IndexOf(scenes);
                    int poolIndex = shutdownOrder.IndexOf(pool);
                    Assert.That(routeIndex, Is.GreaterThanOrEqualTo(0));
                    Assert.That(sceneIndex, Is.GreaterThan(routeIndex));
                    Assert.That(poolIndex, Is.GreaterThan(routeIndex));
                    Assert.That(
                        shutdownOrder.FindAll(handler => ReferenceEquals(handler, routing)),
                        Has.Count.EqualTo(1));
                    await application.ShutdownAsync();
                }
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        private GameApplicationCompositionRoot CreateRoot()
        {
            _rootObject = new GameObject(
                nameof(GameApplicationCompositionRootTests));

            return _rootObject.AddComponent<
                GameApplicationCompositionRoot>();
        }

        private UnityApplicationContext CreateContext()
        {
            return new UnityApplicationContext(
                _rootObject,
                _rootObject.transform,
                true);
        }

        private abstract class RecordingFeatureInstaller :
            GameFeatureInstaller
        {
            public static readonly List<string> Calls =
                new List<string>();

            protected override void InstallFeature(
                ApplicationBuilder builder,
                UnityApplicationContext context)
            {
                Calls.Add(GetType().Name);
            }
        }

        private sealed class FirstFeatureInstaller :
            RecordingFeatureInstaller
        {
        }

        private sealed class MiddleFeatureInstaller :
            RecordingFeatureInstaller
        {
            private static readonly IReadOnlyList<Type>
                InstallationDependencies =
                    new[]
                    {
                        typeof(FirstFeatureInstaller)
                    };

            public override IReadOnlyList<Type> InstallAfter =>
                InstallationDependencies;
        }

        private sealed class FinalFeatureInstaller :
            RecordingFeatureInstaller
        {
            private static readonly IReadOnlyList<Type>
                InstallationDependencies =
                    new[]
                    {
                        typeof(MiddleFeatureInstaller)
                    };

            public override IReadOnlyList<Type> InstallAfter =>
                InstallationDependencies;
        }

        private sealed class CycleFirstFeatureInstaller :
            RecordingFeatureInstaller
        {
            private static readonly IReadOnlyList<Type>
                InstallationDependencies =
                    new[]
                    {
                        typeof(CycleSecondFeatureInstaller)
                    };

            public override IReadOnlyList<Type> InstallAfter =>
                InstallationDependencies;
        }

        private sealed class CycleSecondFeatureInstaller :
            RecordingFeatureInstaller
        {
            private static readonly IReadOnlyList<Type>
                InstallationDependencies =
                    new[]
                    {
                        typeof(CycleFirstFeatureInstaller)
                    };

            public override IReadOnlyList<Type> InstallAfter =>
                InstallationDependencies;
        }
    }
}
