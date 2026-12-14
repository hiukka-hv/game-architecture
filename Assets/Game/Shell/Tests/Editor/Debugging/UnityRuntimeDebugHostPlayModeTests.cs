using System;
using System.Collections;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityArchitect.Platforms.Unity.Diagnostics;

namespace Game.Debugging.Tests
{
    [TestFixture]
    [Category("Integration")]
    public sealed class UnityRuntimeDebugHostPlayModeTests
    {
        private const string SnapshotKey = "UnityArchitect.Tests.Diagnostics.PlayModeSceneSnapshot";
        private bool _setupRefused;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _setupRefused = true;
            Assert.That(Application.isPlaying, Is.False, "Start this fixture in Edit Mode.");
            Assert.That(SessionState.GetString(SnapshotKey, ""), Is.Empty,
                "A previous restoration is pending; do not overwrite its snapshot.");

            AssertRunnerScene();

            EditorSnapshot snapshot = new EditorSnapshot
            {
                StartScenePath = AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene),
            };

            // SessionState survives the Enter/Exit Play Mode domain reloads.
            SessionState.SetString(SnapshotKey, JsonUtility.ToJson(snapshot));
            _setupRefused = false;
            // Keep Play on the empty scene: the scene catalog would otherwise play it through Bootstrap.
            SessionState.SetBool(Game.Bootstrap.Tests.ApplicationStartupFlowTests.SceneCatalogSuspendedKey, true);
            EditorSceneManager.playModeStartScene = null;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode();
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (_setupRefused)
            {
                yield break;
            }
            string json = SessionState.GetString(SnapshotKey, "");
            if (string.IsNullOrEmpty(json))
            {
                yield break;
            }

            if (Application.isPlaying)
            {
                yield return new ExitPlayMode();
            }

            EditorSnapshot snapshot = JsonUtility.FromJson<EditorSnapshot>(
                SessionState.GetString(SnapshotKey, ""));
            try
            {
                // Test Runner owns the user's original scene setup and restores it after teardown.
                EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            }
            finally
            {
                EditorSceneManager.playModeStartScene = string.IsNullOrEmpty(snapshot.StartScenePath)
                    ? null
                    : AssetDatabase.LoadAssetAtPath<SceneAsset>(snapshot.StartScenePath);
                SessionState.EraseBool(Game.Bootstrap.Tests.ApplicationStartupFlowTests.SceneCatalogSuspendedKey);
            }

            AssertRunnerScene();
            Assert.That(AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene),
                Is.EqualTo(snapshot.StartScenePath));
            SessionState.EraseString(SnapshotKey);
        }

        [UnityTest]
        public IEnumerator Host_WhenDestroyedInPlayMode_CancelsAndContainsPendingOperations()
        {
            Assert.That(Application.isPlaying, Is.True);
            Assert.That(SceneManager.GetActiveScene().GetRootGameObjects(), Is.Empty,
                "The fixture must not start the application's Bootstrap or gameplay.");

            yield return VerifyDestruction(CompletionMode.CooperativeCancellation);
            yield return VerifyDestruction(CompletionMode.LateSuccess);
            yield return VerifyDestruction(CompletionMode.LateFailure);
        }

        private static IEnumerator VerifyDestruction(CompletionMode mode)
        {
            DiagnosticsUiConfig config = ScriptableObject.CreateInstance<DiagnosticsUiConfig>();
            GameObject owner = new GameObject("DiagnosticsDestructionProbe");
            UnityRuntimeDebugHost host = owner.AddComponent<UnityRuntimeDebugHost>();
            TaskCompletionSource<bool> completion = new TaskCompletionSource<bool>();
            CancellationToken observed = default;
            CancellationTokenRegistration registration = default;
            try
            {
                host.Configure(config, true);
                host.Initialize(new EmptyServices());
                // No UI is required; disabling rendering must not bypass destruction cleanup.
                host.enabled = false;
                InvokeRun(host, token =>
                {
                    observed = token;
                    if (mode == CompletionMode.CooperativeCancellation)
                    {
                        registration = token.Register(() => completion.TrySetCanceled());
                    }
                    return completion.Task;
                });
                Assert.That(observed.CanBeCanceled, Is.True);
                Assert.That(ReadField<bool>(host, "_busy"), Is.True);

                UnityEngine.Object.Destroy(owner);
                // The Edit Mode runner can resume before a runtime frame commits Destroy.
                double destructionDeadline = EditorApplication.timeSinceStartup + 5d;
                while (owner != null && EditorApplication.timeSinceStartup < destructionDeadline)
                {
                    yield return null;
                }
                Assert.That(owner == null, Is.True, "Unity must finish actual GameObject destruction.");
                Assert.That(observed.IsCancellationRequested, Is.True, mode.ToString());
                Assert.That(ReadField<CancellationTokenSource>(host, "_shutdownSource"), Is.Null);

                if (mode == CompletionMode.LateFailure)
                {
                    LogAssert.Expect(LogType.Exception,
                        new Regex("InvalidOperationException: expected post-destruction failure"));
                    completion.TrySetException(
                        new InvalidOperationException("expected post-destruction failure"));
                }
                else if (mode == CompletionMode.LateSuccess)
                {
                    completion.TrySetResult(true);
                }

                double deadline = Time.realtimeSinceStartupAsDouble + 5d;
                while (ReadField<bool>(host, "_busy") && Time.realtimeSinceStartupAsDouble < deadline)
                {
                    yield return null;
                }
                Assert.That(ReadField<bool>(host, "_busy"), Is.False);
                Assert.That(ReadField<bool>(host, "_operationFailed"),
                    Is.EqualTo(mode == CompletionMode.LateFailure));
                bool wasInvoked = false;
                InvokeRun(host, token =>
                {
                    wasInvoked = true;
                    return Task.CompletedTask;
                });
                Assert.That(wasInvoked, Is.False, "Destroyed hosts cannot accept another action.");
            }
            finally
            {
                if (owner != null)
                {
                    UnityEngine.Object.Destroy(owner);
                }
                completion.TrySetCanceled();
                registration.Dispose();
                UnityEngine.Object.Destroy(config);
            }
            yield return null;
        }

        private static T ReadField<T>(UnityRuntimeDebugHost host, string name)
        {
            FieldInfo field = typeof(UnityRuntimeDebugHost).GetField(name,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null);
            return (T)field.GetValue(host);
        }

        internal static void AssertRunnerScene()
        {
            // Installed Test Framework creates this staging scene before UnitySetUp.
            // Reject unexpected scenes; do not treat arbitrary untitled content as disposable.
            Assert.That(SceneManager.sceneCount, Is.EqualTo(1));
            Scene scene = SceneManager.GetActiveScene();
            Assert.That(scene.path, Is.Empty, "Expected the Test Runner's unsaved staging scene.");
            Assert.That(scene.isDirty, Is.False, "Do not discard changes in the staging scene.");
            GameObject[] roots = scene.GetRootGameObjects();
            int expectedLights = EditorSettings.defaultBehaviorMode == EditorBehaviorMode.Mode2D ? 0 : 1;
            Assert.That(roots.Length, Is.EqualTo(1 + expectedLights),
                "Unexpected staging scene content.");
            int cameras = 0;
            int lights = 0;
            foreach (GameObject root in roots)
            {
                Assert.That(root.transform.childCount, Is.Zero);
                bool isCamera = root.TryGetComponent(out Camera camera);
                bool isLight = root.TryGetComponent(out Light light);
                Assert.That(isCamera ^ isLight, Is.True, "Expected only default camera and light.");
                cameras += isCamera ? 1 : 0;
                lights += isLight ? 1 : 0;
                foreach (Component component in root.GetComponents<Component>())
                {
                    Assert.That(component is Transform || component is Camera ||
                        component is AudioListener || component is Light, Is.True,
                        "Unexpected component in runner scene; isolation refused.");
                }
            }
            Assert.That(cameras, Is.EqualTo(1));
            Assert.That(lights, Is.EqualTo(expectedLights));
        }

        private static void InvokeRun(UnityRuntimeDebugHost host, Func<CancellationToken, Task> action)
        {
            MethodInfo method = typeof(UnityRuntimeDebugHost).GetMethod("RunAsync",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);
            method.Invoke(host, new object[] { "Destruction probe", action });
        }

        private enum CompletionMode
        {
            CooperativeCancellation,
            LateSuccess,
            LateFailure,
        }

        private sealed class EmptyServices : IServiceProvider
        {
            public object GetService(Type serviceType) => null;
        }

        [Serializable]
        private sealed class EditorSnapshot
        {
            public string StartScenePath;
        }
    }
}
