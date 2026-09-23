using System;
using System.Collections;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Game.ApplicationRouting;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.Bootstrap;
using UnityArchitect.Platforms.Unity.Transition;
using UnityArchitect.Systems.Scene;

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
        private int _maximumLoadedSplashSceneCount;
        private Task<ISceneOperation> _pendingTestLoad;
        private ISceneOperation _ownedTestOperation;

        [UnityTearDown]
        public IEnumerator TearDown()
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

            yield return new ExitPlayMode();
        }

        [UnityTest]
        public IEnumerator Startup_WhenBootstrapSceneRuns_ReachesMenuAndShutsDownCleanly()
        {
            yield return new EnterPlayMode();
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
