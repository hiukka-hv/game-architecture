using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.Bootstrap;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.Threading;
using Object = UnityEngine.Object;
using UnityScene = UnityEngine.SceneManagement.Scene;

namespace UnityArchitect.Platforms.Unity.Lifecycle.Tests
{
    [TestFixture]
    public sealed class UnityLifecycleTests
    {
        private const string SceneSnapshotKey = "UnityArchitect.Lifecycle.Tests.SceneSnapshot";

        private UnityScene _previewScene;
        private GameObject _host;
        private IApplication _application;
        private IUnityLifecycle _lifecycle;
        private RecordingLog _log;

        [SetUp]
        public void SetUp()
        {
            _host = null;
            _application = null;
            _lifecycle = null;
            _log = new RecordingLog();
        }

        [TearDown]
        public void TearDown()
        {
            try
            {
                _application?.Dispose();
            }
            finally
            {
                if (_host != null)
                {
                    Object.DestroyImmediate(_host);
                }
                if (_previewScene.IsValid())
                {
                    EditorSceneManager.ClosePreviewScene(_previewScene);
                    _previewScene = default;
                }
            }
        }

        [Test]
        public void ValidateComposition_WhenRuntimeContext_EagerlyCreatesSingleHostDriver()
        {
            _application = Build();
            Assert.That(_host.GetComponents<MonoBehaviour>().Length, Is.EqualTo(1));
            _lifecycle = _application.Services.GetRequiredService<IUnityLifecycle>();
            Assert.That(_lifecycle.HasFocus, Is.EqualTo(Application.isFocused));
            Assert.That(_lifecycle.IsPaused, Is.False);
            Assert.That(_lifecycle.IsQuitting, Is.False);
        }

        [Test]
        public void Build_WhenValidationComposition_DoesNotCreateHostDriver()
        {
            _application = Build(isValidation: true);
            _lifecycle = _application.Services.GetRequiredService<IUnityLifecycle>();
            Assert.That(_lifecycle, Is.Not.Null);
            Assert.That(_host.GetComponents<MonoBehaviour>(), Is.Empty);
        }

        [Test]
        public void Build_WhenDispatcherRejectsMainThread_DoesNotAttachDriver()
        {
            Assert.That(() => Build(isMainThread: false), Throws.Exception);
            Assert.That(_host.GetComponents<MonoBehaviour>(), Is.Empty);
        }

        [UnityTest]
        public IEnumerator HostContracts_WhenIsolatedPlayMode_VerifiesCallbacksAndCleanup()
        {
            SceneSetup[] entryScenes = EditorSceneManager.GetSceneManagerSetup();
            for (int index = 0; index < SceneManager.sceneCount; index++)
            {
                Assert.That(SceneManager.GetSceneAt(index).isDirty, Is.False,
                    "Lifecycle host verification requires saved scenes before entering Play Mode.");
            }
            Assert.That(SessionState.GetString(SceneSnapshotKey, string.Empty), Is.Empty,
                "A previous Lifecycle scene restoration is still pending.");
            SessionState.SetString(SceneSnapshotKey, JsonUtility.ToJson(new SceneSnapshot(entryScenes)));
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode();
            Assert.That(Application.isPlaying, Is.True);

            RunHostCase(Build_WhenHostAlreadyOwned_RejectsWithoutReplacingOwner);
            string[] messages =
            {
                "Update", "LateUpdate", "FixedUpdate", "OnApplicationFocus",
                "OnApplicationPause", "OnLowMemory", "OnApplicationQuit"
            };
            for (int index = 0; index < messages.Length; index++)
            {
                string message = messages[index];
                RunHostCase(() => Callback_WhenSubscriberThrows_LogsAndContinues(message));
            }
            RunHostCase(StateChanged_WhenRepeated_ReportsCommittedStateOnlyOnce);
            RunHostCase(Updated_WhenSubscriptionsChange_PreservesCurrentSnapshot);
            RunHostCase(Updated_WhenHandlerRemoved_RemovesLastMatchingSubscription);
            RunHostCase(Updated_WhenNestedDispatch_PreservesEachSnapshot);
            RunHostCase(Dispose_WhenCalledDuringDispatch_FinishesSnapshotAndDisconnectsFutureCalls);
            RunHostCase(Dispose_WhenHostSurvives_ReusesDisconnectedDriverWithNewOwner);
            RunHostCase(DestroyHost_WhenDriverOwnsLifecycle_DisposesServiceBeforeApplicationShutdown);
        }

        [UnityTearDown]
        public IEnumerator RestoreSceneState()
        {
            string snapshot = SessionState.GetString(SceneSnapshotKey, string.Empty);
            if (string.IsNullOrEmpty(snapshot))
            {
                yield break;
            }
            SceneSnapshot saved = JsonUtility.FromJson<SceneSnapshot>(snapshot);
            if (!saved.HasSnapshot)
            {
                // Retire the invalid earlier harness marker; Test Runner owns its outer scene restoration.
                SessionState.EraseString(SceneSnapshotKey);
                yield break;
            }
            TearDown();
            if (EditorApplication.isPlaying)
            {
                yield return new ExitPlayMode();
            }
            SceneSetup[] scenes = saved.GetScenes();
            if (scenes.Length == 0)
            {
                // Edit Mode Test Runner represents its untitled bootstrap scene with an empty setup.
                EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            }
            else
            {
                EditorSceneManager.RestoreSceneManagerSetup(scenes);
            }
            SceneSetup[] restored = EditorSceneManager.GetSceneManagerSetup();
            Assert.That(restored.Length, Is.EqualTo(scenes.Length));
            for (int index = 0; index < restored.Length; index++)
            {
                Assert.That(restored[index].path, Is.EqualTo(scenes[index].path));
                Assert.That(restored[index].isLoaded, Is.EqualTo(scenes[index].isLoaded));
                Assert.That(restored[index].isActive, Is.EqualTo(scenes[index].isActive));
            }
            Assert.That(EditorApplication.isPlayingOrWillChangePlaymode, Is.False);
            SessionState.EraseString(SceneSnapshotKey);
        }

        private void RunHostCase(Action assertion)
        {
            SetUp();
            try
            {
                assertion();
            }
            finally
            {
                TearDown();
            }
        }

        private void Build_WhenHostAlreadyOwned_RejectsWithoutReplacingOwner()
        {
            Create();
            MonoBehaviour driver = _host.GetComponent<MonoBehaviour>();
            Assert.That(() => Build(), Throws.Exception);
            Assert.That(_host.GetComponents<MonoBehaviour>().Length, Is.EqualTo(1));
            Assert.That(_host.GetComponent<MonoBehaviour>(), Is.SameAs(driver));
            int calls = 0;
            _lifecycle.Updated += () => calls++;
            Send("Update");
            Assert.That(calls, Is.EqualTo(1));
        }

        private void Callback_WhenSubscriberThrows_LogsAndContinues(string message)
        {
            Create();
            int calls = 0;
            Subscribe(message, () => throw new InvalidOperationException("controlled callback"));
            Subscribe(message, () => calls++);
            Send(message);
            Assert.That(calls, Is.EqualTo(1));
            Assert.That(_log.ErrorCount, Is.EqualTo(1));
        }

        private void StateChanged_WhenRepeated_ReportsCommittedStateOnlyOnce()
        {
            Create();
            bool targetFocus = !_lifecycle.HasFocus;
            int focusCalls = 0;
            int pauseCalls = 0;
            int quitCalls = 0;
            _lifecycle.FocusChanged += value =>
            {
                Assert.That(_lifecycle.HasFocus, Is.EqualTo(value));
                focusCalls++;
            };
            _lifecycle.PauseChanged += value =>
            {
                Assert.That(_lifecycle.IsPaused, Is.EqualTo(value));
                pauseCalls++;
            };
            _lifecycle.Quitting += () =>
            {
                Assert.That(_lifecycle.IsQuitting, Is.True);
                quitCalls++;
            };
            _host.SendMessage("OnApplicationFocus", targetFocus);
            _host.SendMessage("OnApplicationFocus", targetFocus);
            Send("OnApplicationPause");
            Send("OnApplicationPause");
            Send("OnApplicationQuit");
            Send("OnApplicationQuit");
            Assert.That(focusCalls, Is.EqualTo(1));
            Assert.That(pauseCalls, Is.EqualTo(1));
            Assert.That(quitCalls, Is.EqualTo(1));
        }

        private void Updated_WhenSubscriptionsChange_PreservesCurrentSnapshot()
        {
            Create();
            List<string> calls = new List<string>();
            Action removed = () => calls.Add("removed");
            Action added = () => calls.Add("added");
            bool changed = false;
            _lifecycle.Updated += () =>
            {
                calls.Add("first");
                if (!changed)
                {
                    changed = true;
                    _lifecycle.Updated -= removed;
                    _lifecycle.Updated += added;
                }
            };
            _lifecycle.Updated += removed;
            Send("Update");
            Send("Update");
            Assert.That(calls, Is.EqualTo(new[] { "first", "removed", "first", "added" }));
        }

        private void Updated_WhenHandlerRemoved_RemovesLastMatchingSubscription()
        {
            Create();
            List<string> calls = new List<string>();
            Action repeated = () => calls.Add("repeated");
            _lifecycle.Updated += repeated;
            _lifecycle.Updated += () => calls.Add("middle");
            _lifecycle.Updated += repeated;
            _lifecycle.Updated -= repeated;
            Send("Update");
            Assert.That(calls, Is.EqualTo(new[] { "repeated", "middle" }));
        }

        private void Updated_WhenNestedDispatch_PreservesEachSnapshot()
        {
            Create();
            List<string> calls = new List<string>();
            bool nested = false;
            _lifecycle.Updated += () =>
            {
                calls.Add(nested ? "nested first" : "outer first");
                if (!nested)
                {
                    nested = true;
                    Send("Update");
                    nested = false;
                }
            };
            _lifecycle.Updated += () => calls.Add(nested ? "nested last" : "outer last");
            Send("Update");
            Assert.That(calls, Is.EqualTo(new[]
            {
                "outer first", "nested first", "nested last", "outer last"
            }));
        }

        private void Dispose_WhenCalledDuringDispatch_FinishesSnapshotAndDisconnectsFutureCalls()
        {
            Create();
            int calls = 0;
            _lifecycle.Updated += () => _application.Dispose();
            _lifecycle.Updated += () => calls++;
            Send("Update");
            Send("Update");
            _application.Dispose();
            Assert.That(calls, Is.EqualTo(1));
            Assert.Throws<ObjectDisposedException>(() => _lifecycle.Updated += () => { });
            Assert.DoesNotThrow(() => _lifecycle.Updated -= () => { });
        }

        private void Dispose_WhenHostSurvives_ReusesDisconnectedDriverWithNewOwner()
        {
            Create();
            MonoBehaviour driver = _host.GetComponent<MonoBehaviour>();
            int oldCalls = 0;
            _lifecycle.LowMemory += () => oldCalls++;
            _application.Dispose();
            Send("OnLowMemory");
            Create();
            int newCalls = 0;
            _lifecycle.LowMemory += () => newCalls++;
            Send("OnLowMemory");
            Assert.That(oldCalls, Is.Zero);
            Assert.That(newCalls, Is.EqualTo(1));
            Assert.That(_host.GetComponents<MonoBehaviour>().Length, Is.EqualTo(1));
            Assert.That(_host.GetComponent<MonoBehaviour>(), Is.SameAs(driver));
        }

        private void DestroyHost_WhenDriverOwnsLifecycle_DisposesServiceBeforeApplicationShutdown()
        {
            Create();
            Object.DestroyImmediate(_host);
            Assert.Throws<ObjectDisposedException>(() => _lifecycle.Updated += () => { });
            Assert.DoesNotThrow(() => _application.Dispose());
            Assert.DoesNotThrow(() => _application.Dispose());
        }

        private void Create()
        {
            _application = Build();
            _lifecycle = _application.Services.GetRequiredService<IUnityLifecycle>();
        }

        private IApplication Build(bool isValidation = false, bool isMainThread = true)
        {
            if (_host == null)
            {
                _host = new GameObject(nameof(UnityLifecycleTests));
                if (!Application.isPlaying)
                {
                    _previewScene = EditorSceneManager.NewPreviewScene();
                    SceneManager.MoveGameObjectToScene(_host, _previewScene);
                }
            }
            ApplicationBuilder builder = new ApplicationBuilder();
            builder.Services.AddSingleton<ILogService>(_log);
            builder.Services.AddSingleton<IMainThreadDispatcher>(new ControlledDispatcher(isMainThread));
            UnityApplicationContext context = new UnityApplicationContext(
                _host, _host.transform, isValidation);
            new UnityLifecycleModule(context).ConfigureServices(builder.Services);
            IApplication application = builder.Build();
            try
            {
                IReadOnlyList<IApplicationCompositionValidator> validators =
                    application.Services.GetServices<IApplicationCompositionValidator>();
                for (int index = 0; index < validators.Count; index++)
                {
                    validators[index].Validate();
                }
                return application;
            }
            catch
            {
                application.Dispose();
                throw;
            }
        }

        private void Send(string message)
        {
            if (message == "OnApplicationFocus")
            {
                _host.SendMessage(message, !_lifecycle.HasFocus);
            }
            else if (message == "OnApplicationPause")
            {
                _host.SendMessage(message, true);
            }
            else
            {
                _host.SendMessage(message);
            }
        }

        private void Subscribe(string message, Action handler)
        {
            switch (message)
            {
                case "Update": _lifecycle.Updated += handler; break;
                case "LateUpdate": _lifecycle.LateUpdated += handler; break;
                case "FixedUpdate": _lifecycle.FixedUpdated += handler; break;
                case "OnApplicationFocus": _lifecycle.FocusChanged += value => handler(); break;
                case "OnApplicationPause": _lifecycle.PauseChanged += value => handler(); break;
                case "OnLowMemory": _lifecycle.LowMemory += handler; break;
                case "OnApplicationQuit": _lifecycle.Quitting += handler; break;
                default: throw new ArgumentOutOfRangeException(nameof(message));
            }
        }

        [Serializable]
        private sealed class SceneSnapshot
        {
            [SerializeField]
            private bool hasSnapshot;
            [SerializeField]
            private SceneRecord[] scenes;

            public SceneSnapshot(SceneSetup[] scenes)
            {
                hasSnapshot = true;
                this.scenes = new SceneRecord[scenes.Length];
                for (int index = 0; index < scenes.Length; index++)
                {
                    this.scenes[index] = new SceneRecord(scenes[index]);
                }
            }

            public bool HasSnapshot => hasSnapshot;

            public SceneSetup[] GetScenes()
            {
                SceneSetup[] result = new SceneSetup[scenes.Length];
                for (int index = 0; index < scenes.Length; index++)
                {
                    result[index] = scenes[index].ToSetup();
                }
                return result;
            }
        }

        [Serializable]
        private sealed class SceneRecord
        {
            [SerializeField]
            private string path;
            [SerializeField]
            private bool isLoaded;
            [SerializeField]
            private bool isActive;

            public SceneRecord(SceneSetup scene)
            {
                path = scene.path;
                isLoaded = scene.isLoaded;
                isActive = scene.isActive;
            }

            public SceneSetup ToSetup()
            {
                return new SceneSetup
                {
                    path = path,
                    isLoaded = isLoaded,
                    isActive = isActive
                };
            }
        }

        private sealed class ControlledDispatcher : IMainThreadDispatcher
        {
            public ControlledDispatcher(bool isMainThread)
            {
                IsMainThread = isMainThread;
            }

            public bool IsMainThread { get; }
            public bool TryPost(Action action) => throw new NotSupportedException();
            public void Post(Action action) => throw new NotSupportedException();
            public Task InvokeAsync(Action action, CancellationToken cancellationToken = default) =>
                throw new NotSupportedException();
            public Task<TResult> InvokeAsync<TResult>(
                Func<TResult> function, CancellationToken cancellationToken = default) =>
                throw new NotSupportedException();
        }

        private sealed class RecordingLog : ILogService
        {
            public int ErrorCount { get; private set; }
            public ILogService ForSource(string source) => this;
            public bool IsEnabled(LogLevel level) => true;
            public void Log(LogLevel level, string message)
            {
            }
            public void Log(LogLevel level, string message, Exception exception)
            {
                if (level == LogLevel.Error)
                {
                    ErrorCount++;
                }
            }
        }
    }
}
