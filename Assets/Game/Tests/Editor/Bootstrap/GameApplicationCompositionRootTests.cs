using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Game.ApplicationRouting;
using Game.Configuration;
using Game.Debugging;
using Game.Gameplay;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Core.Diagnostics;
using UnityArchitect.GameFlow;
using UnityArchitect.Platforms.Unity.Bootstrap;
using UnityArchitect.Platforms.Unity.Diagnostics;
using UnityArchitect.Platforms.Unity.Pooling;
using UnityArchitect.Systems.Scene;
using UnityArchitect.Systems.Scheduling;
using UnityArchitect.Systems.Threading;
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
                    Transform poolRoot = (Transform)ReadDebugField(pool, "_poolRoot");
                    Assert.That(poolRoot, Is.Not.Null);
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
                    ((IDisposable)pool).Dispose();
                    Assert.That(poolRoot == null, Is.True,
                        "Edit Mode disposal must destroy the pool-owned root immediately.");
                    Assert.That(sceneRoot != null, Is.True,
                        "Disposing the pool must preserve its application host.");
                    Assert.DoesNotThrow(() => ((IDisposable)pool).Dispose());
                }
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        [TestCase(GameRuntimeMode.Production, false, false, false)]
        [TestCase(GameRuntimeMode.Production, true, true, false)]
        [TestCase(GameRuntimeMode.Production, false, true, false)]
        [TestCase(GameRuntimeMode.Sandbox, true, false, false)]
        [TestCase(GameRuntimeMode.Sandbox, false, true, false)]
        [TestCase(GameRuntimeMode.Sandbox, true, true, false)]
        [TestCase(GameRuntimeMode.Sandbox, true, true, true)]
        public async Task Diagnostics_WhenComposed_RespectsEnableAndValidationGates(
            GameRuntimeMode mode, bool enableDebug, bool isEnabled, bool isValidation)
        {
            UnityScene scene = EditorSceneManager.OpenPreviewScene(BootstrapScenePath);
            DiagnosticsUiConfig config = null;
            GameRuntimeConfig runtimeConfig = null;
            UnityRuntimeDebugHost host = null;
            try
            {
                GameObject sceneRoot = scene.GetRootGameObjects()[0];
                DebugFeatureInstaller installer =
                    sceneRoot.GetComponentInChildren<DebugFeatureInstaller>(true);
                Assert.That(installer, Is.Not.Null);
                using (SerializedObject serialized = new SerializedObject(installer))
                {
                    SerializedProperty property = serialized.FindProperty("debugConfig");
                    Assert.That(property.objectReferenceValue, Is.Not.Null);
                    config = UnityEngine.Object.Instantiate(
                        (DiagnosticsUiConfig)property.objectReferenceValue);
                    property.objectReferenceValue = config;
                    serialized.ApplyModifiedPropertiesWithoutUndo();
                }

                GameApplicationCompositionRoot root =
                    sceneRoot.GetComponentInChildren<GameApplicationCompositionRoot>(true);
                using (SerializedObject serialized = new SerializedObject(root))
                {
                    SerializedProperty property = serialized.FindProperty("gameRuntimeConfig");
                    Assert.That(property.objectReferenceValue, Is.Not.Null,
                        "Bootstrap scene must reference a GameRuntimeConfig asset.");
                    runtimeConfig = UnityEngine.Object.Instantiate(
                        (GameRuntimeConfig)property.objectReferenceValue);
                    Assert.That(runtimeConfig.LogConfig,
                        Is.SameAs(((GameRuntimeConfig)property.objectReferenceValue).LogConfig),
                        "Cloning GameRuntimeConfig must preserve its LogConfig reference.");
                    JsonUtility.FromJsonOverwrite(
                        "{\"mode\":" + (int)mode + ",\"sandboxOptions\":{\"enableDebug\":" +
                        enableDebug.ToString().ToLowerInvariant() + ",\"enableDiagnostics\":" +
                        isEnabled.ToString().ToLowerInvariant() + "}}", runtimeConfig);
                    property.objectReferenceValue = runtimeConfig;
                    serialized.ApplyModifiedPropertiesWithoutUndo();
                }
                UnityApplicationContext context =
                    new UnityApplicationContext(sceneRoot, sceneRoot.transform, isValidation);
                ApplicationBuilder builder = new ApplicationBuilder();
                builder.Services.AddSingleton(context);
                root.Install(builder, context);
                host = sceneRoot.GetComponent<UnityRuntimeDebugHost>();
                UnityRuntimeLogBuffer logs = sceneRoot.GetComponent<UnityRuntimeLogBuffer>();
                bool shouldCreate = mode == GameRuntimeMode.Sandbox && isEnabled && !isValidation;
                Assert.That(host != null, Is.EqualTo(shouldCreate));
                Assert.That(logs != null, Is.EqualTo(shouldCreate));

                using (IApplication application = builder.Build())
                {
                    GameRuntimeOptions options =
                        application.Services.GetRequiredService<GameRuntimeOptions>();
                    Assert.That(options.Mode, Is.EqualTo(mode));
                    Assert.That(options.IsDebugEnabled,
                        Is.EqualTo(mode == GameRuntimeMode.Sandbox && enableDebug));
                    DebugDataEditorRegistry registry = application.Services.GetService(
                        typeof(DebugDataEditorRegistry)) as DebugDataEditorRegistry;
                    Assert.That(registry != null, Is.EqualTo(shouldCreate));
                    Assert.That(application.Services.GetRequiredService<DiagnosticsUiConfig>(),
                        Is.SameAs(config));
                    Assert.That(application.Services.GetService(
                            typeof(UnityArchitect.Platforms.Unity.Logging.LogConfig)),
                        Is.SameAs(runtimeConfig.LogConfig));
                    if (!shouldCreate)
                    {
                        Assert.That(application.Services.GetServices<IDebugPageProvider>(), Is.Empty,
                            "Disabled diagnostics must not expose QA commands through page providers.");
                        return;
                    }

                    IReadOnlyList<IDebugPageProvider> providers =
                        application.Services.GetServices<IDebugPageProvider>();
                    HashSet<string> ids = new HashSet<string>(StringComparer.Ordinal);
                    SaveDataDebugPageProvider dataPage = null;
                    LogsDebugPageProvider logsPage = null;
                    foreach (IDebugPageProvider provider in providers)
                    {
                        Assert.That(ids.Add(provider.Id), Is.True, "Duplicate diagnostic page ID.");
                        if (provider is SaveDataDebugPageProvider data)
                        {
                            dataPage = data;
                        }
                        if (provider is LogsDebugPageProvider log)
                        {
                            logsPage = log;
                        }
                    }
                    Assert.That(dataPage, Is.Not.Null);
                    Assert.That(logsPage, Is.Not.Null);
                    Assert.That(ids, Does.Contain("remote-config"));
                    Assert.That(ids, Does.Contain("player-progress"));
                    Assert.That(ReadDebugField(dataPage, "_editors"), Is.SameAs(registry));
                    host.Initialize(application.Services);
                    Assert.That(host.enabled, Is.True);
                    Assert.That(ReadDebugField(host, "_logs"), Is.SameAs(logs));
                    Assert.That(ReadDebugField(host, "_logsPageId"), Is.EqualTo(logsPage.Id));
                    Assert.That(ReadDebugField(host, "_showErrors"), Is.Not.Null);
                    IReadOnlyList<IApplicationShutdownHandler> handlers =
                        application.Services.GetServices<IApplicationShutdownHandler>();
                    Assert.That(handlers[handlers.Count - 1], Is.SameAs(host),
                        "Diagnostics must stop before the services used by its pages.");
                    TaskCompletionSource<bool> completion = new TaskCompletionSource<bool>();
                    try
                    {
                        Func<CancellationToken, Task> operation = token => completion.Task;
                        typeof(UnityRuntimeDebugHost).GetMethod("RunAsync",
                            BindingFlags.Instance | BindingFlags.NonPublic).Invoke(host,
                            new object[] { "Composition drain", operation });
                        Task shutdown = application.ShutdownAsync(CancellationToken.None);
                        Assert.That(shutdown.IsCompleted, Is.False);
                        Assert.That(host.enabled, Is.False);
                        Assert.That(sceneRoot != null, Is.True);
                        completion.TrySetResult(true);
                        await shutdown;
                        Assert.That(host != null, Is.True);
                    }
                    finally
                    {
                        completion.TrySetResult(true);
                        await application.ShutdownAsync(CancellationToken.None);
                    }
                }
            }
            finally
            {
                try
                {
                    // Edit Mode composition is explicit; it does not deliver runtime OnDestroy.
                    if (host != null)
                    {
                        typeof(UnityRuntimeDebugHost).GetMethod("OnDestroy",
                            BindingFlags.Instance | BindingFlags.NonPublic).Invoke(host, null);
                    }
                }
                finally
                {
                    EditorSceneManager.ClosePreviewScene(scene);
                    if (config != null)
                    {
                        UnityEngine.Object.DestroyImmediate(config);
                    }
                    if (runtimeConfig != null)
                    {
                        UnityEngine.Object.DestroyImmediate(runtimeConfig);
                    }
                }
            }
        }

        private static object ReadDebugField(object target, string name)
        {
            FieldInfo field = target.GetType().GetField(name,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null);
            return field.GetValue(target);
        }

        [TestCase(false, 1024, 64)]
        [TestCase(true, 3, 1)]
        public void CoreInfrastructure_WhenConfigured_AppliesApplicationBudgets(
            bool configure,
            int expectedCapacity,
            int expectedCallbacks)
        {
            CreateRoot();
            CoreInfrastructureFeatureInstaller installer =
                _rootObject.AddComponent<CoreInfrastructureFeatureInstaller>();
            if (configure)
            {
                using (SerializedObject serialized = new SerializedObject(installer))
                {
                    serialized.FindProperty("maximumPendingOperations").intValue = 3;
                    serialized.FindProperty("maximumOperationsPerUpdate").intValue = 2;
                    serialized.FindProperty("maximumMillisecondsPerUpdate").doubleValue = 1000d;
                    serialized.FindProperty("maxCallbacksPerUpdate").intValue = 1;
                    serialized.ApplyModifiedPropertiesWithoutUndo();
                }
            }

            ApplicationBuilder builder = new ApplicationBuilder();
            installer.Install(builder, CreateContext());
            using (IApplication application = builder.Build())
            {
                IMainThreadDispatcher dispatcher =
                    application.Services.GetRequiredService<IMainThreadDispatcher>();
                int dispatched = 0;
                for (int index = 0; index < expectedCapacity; index++)
                {
                    Assert.That(dispatcher.TryPost(() => dispatched++), Is.True);
                }

                Assert.That(dispatcher.TryPost(() => dispatched++), Is.False);
                if (configure)
                {
                    dispatcher.GetType().GetMethod("MoveNext").Invoke(dispatcher, null);
                    Assert.That(dispatched, Is.EqualTo(2));
                }

                IScheduler scheduler = application.Services.GetRequiredService<IScheduler>();
                int invoked = 0;
                for (int index = 0; index <= expectedCallbacks; index++)
                {
                    scheduler.Schedule(TimeSpan.Zero, () => invoked++);
                }

                scheduler.GetType().GetMethod("Tick", BindingFlags.Instance | BindingFlags.NonPublic)
                    .Invoke(scheduler, null);
                Assert.That(invoked, Is.EqualTo(expectedCallbacks));
                Assert.That(scheduler.ScheduledCount, Is.EqualTo(1));
            }
        }

        [TestCase("maximumPendingOperations", 0d)]
        [TestCase("maximumOperationsPerUpdate", -1d)]
        [TestCase("maximumMillisecondsPerUpdate", 0d)]
        [TestCase("maximumMillisecondsPerUpdate", 1001d)]
        [TestCase("maximumMillisecondsPerUpdate", double.NaN)]
        [TestCase("maximumMillisecondsPerUpdate", double.PositiveInfinity)]
        [TestCase("maxCallbacksPerUpdate", 0d)]
        public void CoreInfrastructure_WhenBudgetInvalid_RejectsBeforeRegistration(
            string fieldName,
            double value)
        {
            CreateRoot();
            CoreInfrastructureFeatureInstaller installer =
                _rootObject.AddComponent<CoreInfrastructureFeatureInstaller>();
            using (SerializedObject serialized = new SerializedObject(installer))
            {
                SerializedProperty property = serialized.FindProperty(fieldName);
                if (property.propertyType == SerializedPropertyType.Float)
                {
                    property.doubleValue = value;
                }
                else
                {
                    property.intValue = (int)value;
                }

                serialized.ApplyModifiedPropertiesWithoutUndo();
            }

            ApplicationBuilder builder = new ApplicationBuilder();
            Assert.Throws<ArgumentOutOfRangeException>(
                () => installer.Install(builder, CreateContext()));

            using (SerializedObject serialized = new SerializedObject(installer))
            {
                SerializedProperty property = serialized.FindProperty(fieldName);
                if (property.propertyType == SerializedPropertyType.Float)
                {
                    property.doubleValue = 1d;
                }
                else
                {
                    property.intValue = 1;
                }

                serialized.ApplyModifiedPropertiesWithoutUndo();
            }

            Assert.DoesNotThrow(() => installer.Install(builder, CreateContext()));
        }

        private GameApplicationCompositionRoot CreateRoot()
        {
            _rootObject = new GameObject(
                nameof(GameApplicationCompositionRootTests));

            GameApplicationCompositionRoot root = _rootObject.AddComponent<
                GameApplicationCompositionRoot>();
            using (SerializedObject serialized = new SerializedObject(root))
            {
                serialized.FindProperty("gameRuntimeConfig").objectReferenceValue =
                    AssetDatabase.LoadAssetAtPath<GameRuntimeConfig>(
                        "Assets/Game/Configs/GameRuntimeConfig.asset");
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }
            return root;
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
