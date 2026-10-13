using System.Collections;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.GameFlow;
using UnityArchitect.Platforms.Unity.Bootstrap;
using UnityArchitect.Platforms.Unity.Transition;
using UnityArchitect.Systems.Scene;

namespace Game.Foundation.Validation
{
    public sealed class ReleaseStartupTests
    {
        [UnityTest]
        [NUnit.Framework.Property("FoundationSnapshot", "SNAPSHOT_PLACEHOLDER")]
        public IEnumerator Startup_WhenImportedFromRelease_ReachesEntryAndShutsDown()
        {
            Assert.AreEqual("UNITY_VERSION_PLACEHOLDER", Application.unityVersion);
            yield return SceneManager.LoadSceneAsync("Bootstrap", LoadSceneMode.Single);
            UnityApplicationBootstrap bootstrap = Object.FindFirstObjectByType<UnityApplicationBootstrap>();
            Assert.IsNotNull(bootstrap);
            Task startup = bootstrap.WaitForStartupAsync().AsTask();
            float deadline = Time.realtimeSinceStartup + 60f;
            while (!startup.IsCompleted && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }

            Assert.IsTrue(startup.IsCompleted);
            Assert.IsFalse(startup.IsFaulted, startup.Exception?.ToString());
            Assert.IsFalse(startup.IsCanceled);
            Assert.IsTrue(bootstrap.Application.Services.GetRequiredService<IGameFlow>().IsCompleted);
            ISceneService scenes = bootstrap.Application.Services.GetRequiredService<ISceneService>();
            Assert.IsTrue(scenes.IsInitialized("persistent"));
            Assert.IsTrue(scenes.IsInitialized("presentation"));
            Assert.IsTrue(scenes.IsInitialized("entry"));
            Assert.AreEqual("Entry", SceneManager.GetActiveScene().name);
            Assert.IsFalse(bootstrap.Application.Services.GetRequiredService<ITransitionService>().IsCovered);
            Task shutdown = bootstrap.ShutdownAsync().AsTask();
            deadline = Time.realtimeSinceStartup + 30f;
            while (!shutdown.IsCompleted && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }

            Assert.IsTrue(shutdown.IsCompleted);
            Assert.IsFalse(shutdown.IsFaulted, shutdown.Exception?.ToString());
            Assert.IsFalse(shutdown.IsCanceled);
            Assert.IsNull(bootstrap.Application);
            Object.Destroy(bootstrap.gameObject);
            yield return null;
        }
    }
}
