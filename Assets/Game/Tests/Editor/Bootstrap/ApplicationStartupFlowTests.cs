using System.Collections;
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
        private const float OperationTimeoutSeconds = 90f;
        private int _maximumLoadedSplashSceneCount;

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (!Application.isPlaying)
            {
                yield break;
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
