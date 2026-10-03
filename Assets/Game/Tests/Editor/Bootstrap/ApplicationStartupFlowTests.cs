using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Game.ApplicationRouting;
using Game.Debugging.Tests;
using Game.Gameplay;
using Game.Persistent;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.Bootstrap;
using UnityArchitect.Platforms.Unity.Diagnostics;
using UnityArchitect.Platforms.Unity.Scene;
using UnityArchitect.Platforms.Unity.Transition;
using UnityArchitect.Systems.Scene;
using UnityArchitect.Systems.PlayerProgress;

namespace Game.Bootstrap.Tests
{
    [TestFixture]
    public sealed class ApplicationStartupFlowTests
    {
        private const string BootstrapSceneName = "Bootstrap";
        private const string LoadingSceneId = "loading";
        private const string LoadingSceneName = "Loading";
        private const string MenuSceneId = "menu";
        private const string MenuSceneName = "Menu";
        private const string PersistentSceneId = "persistent";
        private const string PersistentSceneName = "Persistent";
        private const string SplashSceneId = "splash";
        private const string SplashSceneName = "Splash";
        private const string NavigationLoadingSceneName = "NavigationLoading";
        private const float OperationTimeoutSeconds = 90f;
        private const string IsolationKey = "UnityArchitect.Tests.Startup.Isolation";
        private const string StartSceneKey = "UnityArchitect.Tests.Startup.StartScene";
        private readonly List<ScriptableObject> _saveConfigs = new List<ScriptableObject>();
        private bool _setupRefused;
        private int _isolatedSaveInstallers;
        private int _maximumLoadedSplashSceneCount;
        private Task<ISceneOperation> _pendingTestLoad;
        private ISceneOperation _ownedTestOperation;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _setupRefused = true;
            Assert.That(Application.isPlaying, Is.False);
            UnityRuntimeDebugHostPlayModeTests.AssertRunnerScene();
            RecoverPendingRestoration();
            string directory = "StartupTest_" + Guid.NewGuid().ToString("N");
            Assert.That(Directory.Exists(Path.Combine(Application.persistentDataPath, directory)), Is.False);
            SessionState.SetString(StartSceneKey,
                AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene));
            SessionState.SetString(IsolationKey, directory);
            _setupRefused = false;
            EditorSceneManager.playModeStartScene = null;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield break;
        }

        private static void RecoverPendingRestoration()
        {
            const string missing = "<missing-startup-snapshot>";
            string directory = SessionState.GetString(IsolationKey, "");
            string savedScenePath = SessionState.GetString(StartSceneKey, missing);
            if (string.IsNullOrEmpty(directory))
            {
                Assert.That(savedScenePath, Is.EqualTo(missing),
                    "Orphaned startup snapshot; preserve it for manual investigation.");
                return;
            }

            Assert.That(Application.isPlaying, Is.False);
            Assert.That(directory.StartsWith("StartupTest_", StringComparison.Ordinal), Is.True);
            Assert.That(Guid.TryParseExact(directory.Substring("StartupTest_".Length), "N", out _), Is.True);
            Assert.That(savedScenePath, Is.Not.EqualTo(missing), "Startup snapshot is incomplete.");
            SceneAsset savedScene = string.IsNullOrEmpty(savedScenePath)
                ? null : AssetDatabase.LoadAssetAtPath<SceneAsset>(savedScenePath);
            if (!string.IsNullOrEmpty(savedScenePath))
            {
                Assert.That(savedScene, Is.Not.Null, "Saved start scene is missing; retain recovery evidence.");
            }

            string currentScenePath = AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene);
            Assert.That(string.IsNullOrEmpty(currentScenePath) || currentScenePath == savedScenePath, Is.True,
                "Start scene changed outside this fixture; do not overwrite it.");
            EditorSceneManager.playModeStartScene = savedScene;
            Assert.That(AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene),
                Is.EqualTo(savedScenePath));
            SessionState.EraseString(IsolationKey);
            SessionState.EraseString(StartSceneKey);
            Debug.Log("Recovered the canceled startup fixture's start-scene snapshot; save files retained.");
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (_setupRefused || string.IsNullOrEmpty(SessionState.GetString(IsolationKey, "")))
            {
                yield break;
            }

            // Catch failures from nested cleanup iterators so ExitPlayMode is still attempted.
            Exception cleanupFailure = null;
            Stack<IEnumerator> cleanup = new Stack<IEnumerator>();
            cleanup.Push(CleanupRuntime());
            while (cleanup.Count > 0)
            {
                object next = null;
                bool hasNext = false;
                try
                {
                    hasNext = cleanup.Peek().MoveNext();
                    if (hasNext)
                    {
                        next = cleanup.Peek().Current;
                    }
                }
                catch (Exception exception)
                {
                    cleanupFailure = exception;
                    break;
                }
                if (!hasNext)
                {
                    cleanup.Pop();
                }
                else if (next is IEnumerator nested)
                {
                    cleanup.Push(nested);
                }
                else
                {
                    yield return next;
                }
            }

            SceneManager.sceneLoaded -= IsolateSceneSave;
            foreach (ScriptableObject config in _saveConfigs)
            {
                if (config != null)
                {
                    UnityEngine.Object.Destroy(config);
                }
            }
            _saveConfigs.Clear();
            if (Application.isPlaying)
            {
                yield return new ExitPlayMode();
            }

            string startScene = SessionState.GetString(StartSceneKey, "");
            try
            {
                EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            }
            finally
            {
                EditorSceneManager.playModeStartScene = string.IsNullOrEmpty(startScene)
                    ? null : AssetDatabase.LoadAssetAtPath<SceneAsset>(startScene);
            }
            UnityRuntimeDebugHostPlayModeTests.AssertRunnerScene();
            Assert.That(AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene), Is.EqualTo(startScene));
            // Retain isolated files as failure evidence; never delete or migrate the player's saves.
            SessionState.EraseString(IsolationKey);
            SessionState.EraseString(StartSceneKey);
            if (cleanupFailure != null)
            {
                throw new InvalidOperationException("Startup cleanup failed; Play Mode exit was attempted.",
                    cleanupFailure);
            }
        }

        private IEnumerator CleanupRuntime()
        {
            if (!Application.isPlaying)
            {
                yield break;
            }

            if (_pendingTestLoad != null)
            {
                yield return WaitForTask(_pendingTestLoad, "test scene load cleanup");
                if (_pendingTestLoad.Status == TaskStatus.RanToCompletion)
                {
                    _ownedTestOperation = _pendingTestLoad.GetAwaiter().GetResult();
                }

                _pendingTestLoad = null;
            }

            if (_ownedTestOperation != null)
            {
                Task unloadTask = _ownedTestOperation.UnloadAsync(CancellationToken.None);
                yield return WaitForTask(unloadTask, "test scene unload cleanup");
                unloadTask.GetAwaiter().GetResult();
                _ownedTestOperation = null;
            }

            UnityApplicationBootstrap bootstrap =
                FindLoadedBootstrap();

            if (bootstrap != null &&
                bootstrap.Application != null)
            {
                Task shutdownTask =
                    bootstrap.ShutdownAsync()
                        .AsTask();

                yield return WaitForTask(
                    shutdownTask,
                    "application shutdown during test cleanup");

                shutdownTask.GetAwaiter()
                    .GetResult();
            }

        }

        [UnityTest]
        public IEnumerator Startup_WhenBootstrapSceneRuns_ReachesMenuAndShutsDownCleanly()
        {
            yield return new EnterPlayMode();
            InstallStorageIsolation();
            _maximumLoadedSplashSceneCount =
                CountLoadedScenes(SplashSceneName);

            UnityApplicationBootstrap bootstrap =
                FindLoadedBootstrap();

            if (bootstrap == null)
            {
                AsyncOperation loadOperation =
                    SceneManager.LoadSceneAsync(
                        BootstrapSceneName,
                        LoadSceneMode.Single);

                Assert.That(
                    loadOperation,
                    Is.Not.Null,
                    "Unity did not create a load operation for the Bootstrap scene.");

                yield return loadOperation;

                bootstrap =
                    FindRequiredLoadedBootstrap();
            }

            Task startupTask =
                bootstrap.WaitForStartupAsync()
                    .AsTask();

            yield return WaitForTask(
                startupTask,
                "application startup");

            startupTask.GetAwaiter()
                .GetResult();
            Assert.That(_isolatedSaveInstallers, Is.EqualTo(1),
                "Startup must use exactly one isolated Save installer.");

            Assert.That(
                _maximumLoadedSplashSceneCount,
                Is.LessThanOrEqualTo(1),
                "Startup loaded more than one Splash scene concurrently.");

            Assert.That(
                bootstrap.Application,
                Is.Not.Null,
                "Bootstrap released the application before startup completed.");

            ISceneService sceneService =
                bootstrap.Application.Services
                    .GetRequiredService<ISceneService>();

            ITransitionService transitionService =
                bootstrap.Application.Services
                    .GetRequiredService<ITransitionService>();

            IApplicationRouteNavigator routeNavigator =
                bootstrap.Application.Services
                    .GetRequiredService<IApplicationRouteNavigator>();

            Assert.That(
                SceneManager.GetActiveScene().name,
                Is.EqualTo(MenuSceneName));

            Assert.That(routeNavigator.CurrentRoute, Is.Not.Null);
            Assert.That(routeNavigator.CurrentRoute.Id, Is.EqualTo("menu"));
            GamePlayerProgressService progress = bootstrap.Application.Services
                .GetRequiredService<ISharedServiceProvider>().GetRequiredService<GamePlayerProgressService>();
            Assert.That(progress.IsOpen, Is.True);
            Assert.That(progress.Session.Read(MissionProgressDefinitions.Results).LastSequence, Is.Zero);
            Assert.That(progress.Session.Read(MissionProgressDefinitions.Rewards).CoinBalance, Is.Zero);

            // Exercise the actual local-load handoff without resetting the application or its shared services.
            PlayerProgressSession oldProgress = progress.Session;
            int oldMenuHandle = SceneManager.GetSceneByName(MenuSceneName).handle;
            PlayerProgressDraft unsaved = oldProgress.BeginEdit();
            unsaved.Set(MissionProgressDefinitions.Results, new MissionResultData { LastSequence = 99 });
            Task<PlayerProgressCommitResult> edit = progress.CommitAsync(oldProgress, unsaved, false);
            yield return WaitForTask(edit, "unsaved progress edit");
            Assert.That(edit.GetAwaiter().GetResult().Success, Is.True);
            GamePlayerProgressLoadFlow loadFlow = bootstrap.Application.Services
                .GetRequiredService<ISharedServiceProvider>().GetRequiredService<GamePlayerProgressLoadFlow>();
            Task reload = loadFlow.LoadSavedAsync(
                bootstrap.Application.Services.GetRequiredService<IApplicationRouteRestart>());
            yield return WaitForTask(reload, "saved progress load and route rebuild");
            reload.GetAwaiter().GetResult();
            Assert.That(progress.Session, Is.Not.SameAs(oldProgress));
            Assert.That(progress.Session.Read(MissionProgressDefinitions.Results).LastSequence, Is.Zero);
            Assert.That(bootstrap.Application.Services.GetRequiredService<ISharedServiceProvider>()
                .GetRequiredService<GamePlayerProgressService>(), Is.SameAs(progress));
            Assert.That(bootstrap.Application.Services.GetRequiredService<ISceneService>(), Is.SameAs(sceneService));
            Assert.That(routeNavigator.CurrentRoute,
                Is.SameAs(bootstrap.Application.Services.GetRequiredService<ApplicationRoutingConfig>().InitialRoute));
            Assert.That(SceneManager.GetSceneByName(MenuSceneName).handle, Is.Not.EqualTo(oldMenuHandle));
            Assert.That(progress.CanEditData, Is.True);

            ApplicationRoutingConfig routingConfig =
                bootstrap.Application.Services.GetRequiredService<ApplicationRoutingConfig>();
            ApplicationRoute gameplayRoute = null;
            foreach (ApplicationRoute route in routingConfig.GetRoutes())
            {
                if (route.Id == "gameplay")
                {
                    gameplayRoute = route;
                }
            }
            Assert.That(gameplayRoute, Is.Not.Null, "The sample gameplay route is required for restart coverage.");
            Task enterGameplay = routeNavigator.NavigateAsync(gameplayRoute).AsTask();
            yield return WaitForTask(enterGameplay, "enter gameplay before progress load");
            enterGameplay.GetAwaiter().GetResult();
            PlayerProgressSession gameplayProgress = progress.Session;
            Task reloadFromGameplay = loadFlow.LoadSavedAsync(
                bootstrap.Application.Services.GetRequiredService<IApplicationRouteRestart>());
            yield return WaitForTask(reloadFromGameplay, "load progress from gameplay");
            reloadFromGameplay.GetAwaiter().GetResult();
            Assert.That(progress.Session, Is.Not.SameAs(gameplayProgress));
            Assert.That(routeNavigator.CurrentRoute, Is.SameAs(routingConfig.InitialRoute));
            Assert.That(sceneService.IsLoaded(gameplayRoute.Scene.Id), Is.False);
            Assert.That(progress.CanEditData, Is.True);

            Assert.That(
                sceneService.IsLoaded(PersistentSceneId),
                Is.True);
            Assert.That(
                sceneService.IsInitialized(PersistentSceneId),
                Is.True);
            Assert.That(
                sceneService.IsLoaded(MenuSceneId),
                Is.True);
            Assert.That(
                sceneService.IsInitialized(MenuSceneId),
                Is.True);

            Assert.That(
                sceneService.IsLoaded(LoadingSceneId),
                Is.False);
            Assert.That(
                sceneService.IsLoaded(SplashSceneId),
                Is.False);
            AssertSceneIsNotLoaded(BootstrapSceneName);
            AssertSceneIsNotLoaded(LoadingSceneName);
            AssertSceneIsNotLoaded(SplashSceneName);

            Assert.That(
                transitionService.IsCovered,
                Is.False,
                "The startup transition remained covered after Menu committed.");
            Assert.That(
                transitionService.IsTransitioning,
                Is.False,
                "The startup transition was still running after startup completed.");

            UnityRuntimeDebugHost diagnostics = bootstrap.GetComponent<UnityRuntimeDebugHost>();
            Task shutdownTask =
                bootstrap.ShutdownAsync()
                    .AsTask();

            yield return WaitForTask(
                shutdownTask,
                "application shutdown");

            shutdownTask.GetAwaiter()
                .GetResult();

            Assert.That(
                bootstrap.Application,
                Is.Null);
            if (diagnostics != null)
            {
                Assert.That(diagnostics.enabled, Is.False,
                    "Diagnostics must stop when the application shuts down, even while its object survives.");
            }

            AssertSceneIsNotLoaded(MenuSceneName);
            AssertSceneIsNotLoaded(PersistentSceneName);
        }

        [UnityTest]
        public IEnumerator Addressables_WhenCancelledAfterLoadStarts_UnloadsAndAllowsRetry()
        {
            return RunAddressablesFailureScenario(AddressablesFailureScenario.CancelAtStart);
        }

        [UnityTest]
        public IEnumerator Addressables_WhenCancelledAtLoadCompletion_UnloadsAndAllowsRetry()
        {
            return RunAddressablesFailureScenario(AddressablesFailureScenario.CancelAtCompletion);
        }

        [UnityTest]
        public IEnumerator Addressables_WhenAddressIsMissing_FailsAndAllowsNextLoad()
        {
            return RunAddressablesFailureScenario(AddressablesFailureScenario.MissingAddress);
        }

        private IEnumerator RunAddressablesFailureScenario(AddressablesFailureScenario scenario)
        {
            yield return new EnterPlayMode();
            InstallStorageIsolation();
            Assert.That(Application.isPlaying, Is.True);
            UnityApplicationBootstrap bootstrap = FindLoadedBootstrap();
            if (bootstrap == null)
            {
                AsyncOperation bootstrapLoad = SceneManager.LoadSceneAsync(
                    BootstrapSceneName,
                    LoadSceneMode.Single);
                Assert.That(bootstrapLoad, Is.Not.Null);
                yield return bootstrapLoad;
                bootstrap = FindRequiredLoadedBootstrap();
            }

            Task startupTask = bootstrap.WaitForStartupAsync().AsTask();
            yield return WaitForTask(startupTask, "startup before Addressables failure");
            startupTask.GetAwaiter().GetResult();

            ISceneLoader loader = bootstrap.Application.Services.GetRequiredService<ISceneLoader>();
            IProgressSceneLoader progressLoader = loader as IProgressSceneLoader;
            Assert.That(progressLoader, Is.Not.Null);
            ApplicationRoutingConfig config = bootstrap.Application.Services
                .GetRequiredService<ApplicationRoutingConfig>();
            Assert.That(config.NavigationLoadingScene, Is.Not.Null);
            SceneDefinition definition = config.NavigationLoadingScene.CreateDefinition();
            AssertSceneIsNotLoaded(NavigationLoadingSceneName);
            int sceneCountBefore = SceneManager.sceneCount;

            using (CancellationTokenSource cancellation = new CancellationTokenSource())
            {
                CancelSceneLoadProgress progress = new CancelSceneLoadProgress(
                    cancellation,
                    scenario == AddressablesFailureScenario.CancelAtCompletion ? 1f : 0f);
                string missingAddress = "tests/missing-scene-" + Guid.NewGuid().ToString("N");
                if (scenario == AddressablesFailureScenario.MissingAddress)
                {
                    // Expect only this deliberately invalid key; other errors still fail the test.
                    LogAssert.Expect(LogType.Error, new Regex(
                        "InvalidKeyException.*" + Regex.Escape(missingAddress),
                        RegexOptions.Singleline));
                    _pendingTestLoad = loader.LoadAsync(
                        new SceneDefinition("test-missing", missingAddress));
                }
                else
                {
                    _pendingTestLoad = progressLoader.LoadAsync(
                        definition,
                        progress,
                        cancellation.Token);
                }

                yield return WaitForTask(_pendingTestLoad, "Addressables failure and cleanup");
                Exception failure = null;
                try
                {
                    _ownedTestOperation = _pendingTestLoad.GetAwaiter().GetResult();
                }
                catch (Exception exception)
                {
                    failure = exception;
                }

                _pendingTestLoad = null;
                Assert.That(failure, Is.Not.Null);
                if (scenario == AddressablesFailureScenario.MissingAddress)
                {
                    Assert.That(failure.GetType().Name, Is.EqualTo("InvalidKeyException"));
                    Assert.That(failure.Message, Does.Contain(missingAddress));
                }
                else
                {
                    Assert.That(progress.DidCancel, Is.True);
                    Assert.That(failure, Is.InstanceOf<OperationCanceledException>());
                }

                AssertSceneIsNotLoaded(NavigationLoadingSceneName);
                Assert.That(SceneManager.sceneCount, Is.EqualTo(sceneCountBefore));
            }

            // A real follow-up load/activation proves the inactive scene queue was drained.
            _pendingTestLoad = loader.LoadAsync(definition);
            yield return WaitForTask(_pendingTestLoad, "Addressables retry load");
            _ownedTestOperation = _pendingTestLoad.GetAwaiter().GetResult();
            _pendingTestLoad = null;
            Task activation = _ownedTestOperation.ActivateContentAsync();
            yield return WaitForTask(activation, "Addressables retry activation");
            activation.GetAwaiter().GetResult();
            Assert.That(_ownedTestOperation.IsInitialized, Is.True);
            Assert.That(CountLoadedScenes(NavigationLoadingSceneName), Is.EqualTo(1));

            Task unload = _ownedTestOperation.UnloadAsync();
            yield return WaitForTask(unload, "Addressables retry unload");
            unload.GetAwaiter().GetResult();
            _ownedTestOperation = null;
            AssertSceneIsNotLoaded(NavigationLoadingSceneName);
            Assert.That(SceneManager.sceneCount, Is.EqualTo(sceneCountBefore));
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo(MenuSceneName));
        }

        private enum AddressablesFailureScenario
        {
            CancelAtStart,
            CancelAtCompletion,
            MissingAddress
        }

        private sealed class CancelSceneLoadProgress : IProgress<float>
        {
            private readonly CancellationTokenSource _cancellation;
            private readonly float _threshold;

            public CancelSceneLoadProgress(CancellationTokenSource cancellation, float threshold)
            {
                _cancellation = cancellation;
                _threshold = threshold;
            }

            public bool DidCancel { get; private set; }

            public void Report(float value)
            {
                if (!DidCancel && value >= _threshold)
                {
                    DidCancel = true;
                    _cancellation.Cancel();
                }
            }
        }

        private void InstallStorageIsolation()
        {
            Assert.That(SceneManager.GetActiveScene().GetRootGameObjects(), Is.Empty,
                "Storage isolation must be installed before Bootstrap can start.");
            Assert.That(FindLoadedBootstrap(), Is.Null);
            string directory = SessionState.GetString(IsolationKey, "");
            Assert.That(directory.StartsWith("StartupTest_", StringComparison.Ordinal), Is.True);
            Assert.That(Guid.TryParseExact(directory.Substring("StartupTest_".Length), "N", out _), Is.True);
            Assert.That(typeof(SaveServiceInstaller).GetField("saveConfig",
                BindingFlags.Instance | BindingFlags.NonPublic), Is.Not.Null);
            SceneManager.sceneLoaded += IsolateSceneSave;
        }

        private void IsolateSceneSave(Scene scene, LoadSceneMode mode)
        {
            // UnitySceneOperation awaits activation before building the scene service scope.
            // sceneLoaded runs in activation, before that continuation and Save construction.
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (SaveServiceInstaller installer in root.GetComponentsInChildren<SaveServiceInstaller>(true))
                {
                    FieldInfo field = typeof(SaveServiceInstaller).GetField("saveConfig",
                        BindingFlags.Instance | BindingFlags.NonPublic);
                    // Fail closed: remove the production reference before validating the test clone.
                    field.SetValue(installer, null);
                    UnitySceneRoot sceneRoot = installer.GetComponentInParent<UnitySceneRoot>();
                    Assert.That(sceneRoot == null || !sceneRoot.IsInitialized, Is.True);
                    if (sceneRoot != null)
                    {
                        Assert.That(typeof(UnitySceneRoot).GetField("_serviceScope",
                            BindingFlags.Instance | BindingFlags.NonPublic).GetValue(sceneRoot), Is.Null,
                            "Save isolation must precede scene service construction.");
                    }
                    // Inspect the serialized installer boundary without adding a test assembly edge.
                    ScriptableObject config = ScriptableObject.CreateInstance(field.FieldType);
                    _saveConfigs.Add(config);
                    string directory = SessionState.GetString(IsolationKey, "");
                    Assert.That(directory.StartsWith("StartupTest_", StringComparison.Ordinal), Is.True);
                    Assert.That(Guid.TryParseExact(directory.Substring("StartupTest_".Length), "N", out _), Is.True);
                    JsonUtility.FromJsonOverwrite("{\"directoryName\":\"" + directory + "\"}", config);
                    field.FieldType.GetMethod("Validate").Invoke(config, null);
                    Assert.That(field.FieldType.GetMethod("ResolveDirectoryPath").Invoke(config, null),
                        Is.EqualTo(Path.Combine(Application.persistentDataPath, directory)));
                    field.SetValue(installer, config);
                    _isolatedSaveInstallers++;
                }
            }
        }

        private IEnumerator WaitForTask(
            Task task,
            string operationName)
        {
            Assert.That(task, Is.Not.Null);

            float deadline =
                Time.realtimeSinceStartup + OperationTimeoutSeconds;

            while (!task.IsCompleted &&
                   Time.realtimeSinceStartup < deadline)
            {
                _maximumLoadedSplashSceneCount = Mathf.Max(
                    _maximumLoadedSplashSceneCount,
                    CountLoadedScenes(SplashSceneName));
                yield return null;
            }

            Assert.That(
                task.IsCompleted,
                Is.True,
                $"Timed out while waiting for {operationName}.");
        }

        private static int CountLoadedScenes(string sceneName)
        {
            int count = 0;
            for (int index = 0; index < SceneManager.sceneCount; index++)
            {
                Scene scene = SceneManager.GetSceneAt(index);
                if (scene.isLoaded && scene.name == sceneName)
                {
                    count++;
                }
            }

            return count;
        }

        private static UnityApplicationBootstrap
            FindRequiredLoadedBootstrap()
        {
            UnityApplicationBootstrap bootstrap =
                FindLoadedBootstrap();

            Assert.That(
                bootstrap,
                Is.Not.Null,
                "No loaded UnityApplicationBootstrap was found.");

            return bootstrap;
        }

        private static UnityApplicationBootstrap FindLoadedBootstrap()
        {
            UnityApplicationBootstrap[] candidates =
                Resources.FindObjectsOfTypeAll<
                    UnityApplicationBootstrap>();

            UnityApplicationBootstrap result = null;

            for (int index = 0;
                 index < candidates.Length;
                 index++)
            {
                UnityApplicationBootstrap candidate =
                    candidates[index];

                if (candidate == null ||
                    !candidate.gameObject.scene.IsValid() ||
                    !candidate.gameObject.scene.isLoaded)
                {
                    continue;
                }

                Assert.That(
                    result,
                    Is.Null,
                    "More than one loaded UnityApplicationBootstrap was found.");

                result = candidate;
            }

            return result;
        }

        private static void AssertSceneIsNotLoaded(
            string sceneName)
        {
            Scene scene =
                SceneManager.GetSceneByName(sceneName);

            Assert.That(
                scene.IsValid() && scene.isLoaded,
                Is.False,
                $"Scene '{sceneName}' is still loaded.");
        }
    }
}
