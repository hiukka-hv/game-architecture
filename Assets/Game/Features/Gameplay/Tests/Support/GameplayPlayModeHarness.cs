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
    /// <summary>
    /// Steps for Edit Mode integration tests that run the real application in Play Mode: boot it, wait for tasks
    /// and for player frames, and shut it down. Yield the <c>EnterPlayMode</c> and <c>ExitPlayMode</c> instructions
    /// from the test itself. In these tests <c>yield return null</c> is an editor tick, not a player frame, so
    /// objects released with <c>Destroy</c> may still exist; <see cref="WaitTask"/> waits for player frames after
    /// the task. Editor main thread only.
    /// </summary>
    public static class GameplayPlayModeHarness
    {
        public const float TimeoutSeconds = 90f;
        private const string BootstrapScene = "Bootstrap";

        /// <summary>Finds or loads the Bootstrap scene, waits for startup and hands over the app services.</summary>
        public static IEnumerator StartApplication(Action<IServiceProvider> ready)
        {
            UnityApplicationBootstrap bootstrap = FindBootstrap();
            if (bootstrap == null)
            {
                yield return SceneManager.LoadSceneAsync(BootstrapScene, LoadSceneMode.Single);
                bootstrap = FindBootstrap();
            }

            Assert.That(bootstrap, Is.Not.Null, "The Bootstrap scene has no application bootstrap.");
            yield return WaitTask(bootstrap.WaitForStartupAsync().AsTask(), "application startup");
            ready(bootstrap.Application.Services);
        }

        /// <summary>Shuts the running application down; call from the tear down before exiting Play Mode.</summary>
        public static IEnumerator ShutdownApplication()
        {
            UnityApplicationBootstrap bootstrap = Application.isPlaying ? FindBootstrap() : null;
            if (bootstrap != null && bootstrap.Application != null)
            {
                yield return WaitTask(bootstrap.ShutdownAsync().AsTask(), "application shutdown");
            }
        }

        /// <summary>Waits for a task, rethrows its failure, then lets two player frames run.</summary>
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

        /// <summary>Waits until a condition holds, failing after the timeout.</summary>
        public static IEnumerator WaitUntil(Func<bool> condition, string what)
        {
            float deadline = Time.realtimeSinceStartup + TimeoutSeconds;
            while (!condition() && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }

            Assert.That(condition(), Is.True, $"Timed out: {what}.");
        }

        /// <summary>Waits until the player has advanced by <paramref name="count"/> frames.</summary>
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
