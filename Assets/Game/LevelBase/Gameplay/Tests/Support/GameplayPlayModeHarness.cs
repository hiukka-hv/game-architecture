using System;
using System.Collections;
using System.Linq;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityArchitect.Platforms.Unity.Bootstrap;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.Tests
{
    public static class GameplayPlayModeHarness
    {
        public const float TimeoutSeconds = 90f;
        private const string BootstrapScene = "Bootstrap";

        public static IServiceProvider Services { get; private set; }

        public static IEnumerator StartApplication()
        {
            Services = null;
            // Edit Mode tests do not await operations of a nested enumerator, so they are polled.
            UnityApplicationBootstrap bootstrap = FindBootstrap();
            if (bootstrap == null)
            {
                AsyncOperation load = SceneManager.LoadSceneAsync(BootstrapScene, LoadSceneMode.Single);
                yield return WaitUntil(() => load.isDone, "the Bootstrap scene loads");
            }

            yield return WaitUntil(() => (bootstrap = FindBootstrap()) != null, "the application bootstrap appears");
            yield return WaitTask(bootstrap.WaitForStartupAsync().AsTask(), "application startup");
            Services = bootstrap.Application.Services;
        }

        public static IEnumerator ShutdownApplication()
        {
            Services = null;
            UnityApplicationBootstrap bootstrap = Application.isPlaying ? FindBootstrap() : null;
            if (bootstrap != null && bootstrap.Application != null)
            {
                yield return WaitTask(bootstrap.ShutdownAsync().AsTask(), "application shutdown");
            }
        }

        public static IEnumerator WaitTask(Task task, string what)
        {
            float deadline = Time.realtimeSinceStartup + TimeoutSeconds;
            while (!task.IsCompleted && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }

            Assert.That(task.IsCompleted, Is.True, $"Timed out: {what}.");
            task.GetAwaiter().GetResult();
            yield return WaitPlayerFrames(2);
        }

        public static IEnumerator WaitUntil(Func<bool> condition, string what)
        {
            float deadline = Time.realtimeSinceStartup + TimeoutSeconds;
            while (!condition() && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }

            Assert.That(condition(), Is.True, $"Timed out: {what}.");
        }

        public static IEnumerator WaitPlayerFrames(int count)
        {
            int target = Time.frameCount + count;
            while (Time.frameCount < target)
            {
                yield return null;
            }
        }

        private static UnityApplicationBootstrap FindBootstrap() =>
            Resources.FindObjectsOfTypeAll<UnityApplicationBootstrap>()
                .FirstOrDefault(candidate => candidate != null && candidate.gameObject.scene.IsValid() &&
                    candidate.gameObject.scene.isLoaded);
    }
}
