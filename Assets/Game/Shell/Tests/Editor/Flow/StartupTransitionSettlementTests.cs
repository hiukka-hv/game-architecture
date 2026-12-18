using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Game.Loading;
using Game.Splash;
using Game.Tests;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityArchitect.GameFlow;
using UnityArchitect.Platforms.Unity.Transition;
using UnityArchitect.Systems.Scene;
using Object = UnityEngine.Object;

namespace Game.Flow.Tests
{
    [Timeout(10000)]
    public sealed class StartupTransitionSettlementTests
    {
        private const string LoadingStepPath = "Assets/Game/Shell/Shared/Configs/Flow/Steps/EnterLoadingGameFlowStep.asset";

        [Test]
        public async Task SplashEnter_WhenSuccessful_StartsSplashBeforeReveal()
        {
            using (StepFixture fixture = new StepFixture())
            {
                UniTaskCompletionSource splash = new UniTaskCompletionSource();
                fixture.Splash.Enter = token => splash.Task;
                Task run = fixture.EnterSplash.ExecuteAsync(fixture.Context).AsTask();

                try
                {
                    Assert.That(fixture.Calls, Is.EqualTo(new[] { "enter" }));
                    await fixture.Transition.RevealStarted.Task;
                    Assert.That(fixture.Calls, Is.EqualTo(new[] { "enter", "reveal" }));
                    Assert.That(run.IsCompleted, Is.False);
                    splash.TrySetResult();
                    await run;
                }
                finally
                {
                    splash.TrySetResult();
                    await ObserveCompletionAsync(run);
                }
            }
        }

        [Test]
        public async Task SplashEnter_WhenCancelledBeforeNextFrame_AwaitsAdmittedSplash()
        {
            using (StepFixture fixture = new StepFixture())
            using (CancellationTokenSource source = new CancellationTokenSource())
            {
                UniTaskCompletionSource splash = new UniTaskCompletionSource();
                fixture.Splash.Enter = token => splash.Task;
                Task run = fixture.EnterSplash.ExecuteAsync(fixture.Context, source.Token).AsTask();

                try
                {
                    source.Cancel();
                    await UniTask.NextFrame();
                    Assert.That(run.IsCompleted, Is.False);
                    Assert.That(fixture.Calls, Is.EqualTo(new[] { "enter" }));
                    splash.TrySetResult();
                    await AsyncAssert.CatchAsync<OperationCanceledException>(() => run);
                }
                finally
                {
                    splash.TrySetResult();
                    await ObserveCompletionAsync(run);
                }
            }
        }

        [TestCase(true)]
        [TestCase(false)]
        public async Task RunAsync_WhenOneBranchFaults_CancelsPeerAndRetainsItsSettlement(bool splashFails)
        {
            UniTaskCompletionSource splash = new UniTaskCompletionSource();
            UniTaskCompletionSource transition = new UniTaskCompletionSource();
            CancellationToken splashToken = default;
            CancellationToken transitionToken = default;
            InvalidOperationException failure = new InvalidOperationException("branch failure");
            Task run = StartupTransitionExecution.RunAsync(token =>
            {
                splashToken = token;
                return splash.Task;
            }, token =>
            {
                transitionToken = token;
                return transition.Task;
            }, default).AsTask();

            try
            {
                UniTaskCompletionSource failed = splashFails ? splash : transition;
                UniTaskCompletionSource pending = splashFails ? transition : splash;
                failed.TrySetException(failure);
                Assert.That(splashToken.IsCancellationRequested, Is.True);
                Assert.That(transitionToken.IsCancellationRequested, Is.True);
                Assert.That(run.IsCompleted, Is.False);
                pending.TrySetResult();
                Assert.That(await AsyncAssert.ThrowsAsync<InvalidOperationException>(() => run), Is.SameAs(failure));
            }
            finally
            {
                splash.TrySetResult();
                transition.TrySetResult();
                await ObserveCompletionAsync(run);
            }
        }

        [Test]
        public async Task RunAsync_WhenFirstBranchThrowsSynchronously_DoesNotAdmitPeer()
        {
            InvalidOperationException failure = new InvalidOperationException("synchronous splash failure");
            int calls = 0;
            InvalidOperationException actual = await AsyncAssert.ThrowsAsync<InvalidOperationException>(() =>
                StartupTransitionExecution.RunAsync(token => throw failure, token =>
                {
                    calls++;
                    return UniTask.CompletedTask;
                }, default).AsTask());

            Assert.That(actual, Is.SameAs(failure));
            Assert.That(calls, Is.Zero);
        }

        [Test]
        public async Task RunAsync_WhenSecondBranchThrowsSynchronously_RetainsFirstBranch()
        {
            UniTaskCompletionSource splash = new UniTaskCompletionSource();
            InvalidOperationException failure = new InvalidOperationException("synchronous transition failure");
            Task run = StartupTransitionExecution.RunAsync(token => splash.Task, token => throw failure, default).AsTask();

            try
            {
                Assert.That(run.IsCompleted, Is.False);
                splash.TrySetResult();
                Assert.That(await AsyncAssert.ThrowsAsync<InvalidOperationException>(() => run), Is.SameAs(failure));
            }
            finally
            {
                splash.TrySetResult();
                await ObserveCompletionAsync(run);
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task RunAsync_WhenBothBranchesFail_SelectsOutcomeAndObservesSecondary(bool cancelParent)
        {
            using (CancellationTokenSource source = new CancellationTokenSource())
            {
                UniTaskCompletionSource splash = new UniTaskCompletionSource();
                UniTaskCompletionSource transition = new UniTaskCompletionSource();
                InvalidOperationException splashFailure = new InvalidOperationException("late splash failure");
                InvalidOperationException transitionFailure = new InvalidOperationException("transition failure");
                Task run = StartupTransitionExecution.RunAsync(token => splash.Task, token => transition.Task, source.Token).AsTask();

                try
                {
                    transition.TrySetException(transitionFailure);
                    Assert.That(run.IsCompleted, Is.False);
                    if (cancelParent)
                    {
                        source.Cancel();
                        LogAssert.Expect(LogType.Exception, new Regex("late splash failure"));
                    }

                    LogAssert.Expect(LogType.Exception, new Regex("transition failure"));
                    splash.TrySetException(splashFailure);
                    if (cancelParent)
                    {
                        OperationCanceledException actual = await AsyncAssert.CatchAsync<OperationCanceledException>(() => run);
                        Assert.That(actual.CancellationToken, Is.EqualTo(source.Token));
                    }
                    else
                    {
                        Assert.That(await AsyncAssert.ThrowsAsync<InvalidOperationException>(() => run), Is.SameAs(splashFailure));
                    }
                }
                finally
                {
                    splash.TrySetResult();
                    transition.TrySetResult();
                    await ObserveCompletionAsync(run);
                }
            }
        }

        [Test]
        public async Task RunAsync_WhenPeerCancellationCallbackThrows_PreservesFailureAndAwaitsPeer()
        {
            UniTaskCompletionSource splash = new UniTaskCompletionSource();
            UniTaskCompletionSource transition = new UniTaskCompletionSource();
            InvalidOperationException failure = new InvalidOperationException("primary splash failure");
            CancellationTokenRegistration registration = default;
            Task run = StartupTransitionExecution.RunAsync(token => splash.Task, token =>
            {
                registration = token.Register(() => throw new InvalidOperationException("peer callback failed"));
                return transition.Task;
            }, default).AsTask();

            try
            {
                splash.TrySetException(failure);
                Assert.That(run.IsCompleted, Is.False);
                LogAssert.Expect(LogType.Exception, new Regex("peer callback failed"));
                transition.TrySetResult();
                Assert.That(await AsyncAssert.ThrowsAsync<InvalidOperationException>(() => run), Is.SameAs(failure));
            }
            finally
            {
                splash.TrySetResult();
                transition.TrySetResult();
                await ObserveCompletionAsync(run);
                registration.Dispose();
            }
        }

        [Test]
        public async Task EnterLoading_WhenCoverPending_DoesNotActivateOrUnloadScene()
        {
            using (StepFixture fixture = new StepFixture())
            {
                UniTaskCompletionSource cover = new UniTaskCompletionSource();
                fixture.Transition.Cover = token => cover.Task;
                Task run = fixture.EnterLoading.ExecuteAsync(fixture.Context).AsTask();

                try
                {
                    Assert.That(fixture.Calls, Is.EqualTo(new[] { "ready", "exit", "cover" }));
                    Assert.That(run.IsCompleted, Is.False);
                    cover.TrySetResult();
                    await AwaitWithEditorFramesAsync(run);
                    Assert.That(fixture.Calls, Is.EqualTo(new[] { "ready", "exit", "cover", "activate", "show", "unload", "reveal" }));
                }
                finally
                {
                    cover.TrySetResult();
                    await ObserveCompletionAsync(run);
                }
            }
        }

        [Test]
        public async Task EnterLoading_WhenSplashExitFails_DoesNotAdvanceHandoff()
        {
            using (StepFixture fixture = new StepFixture())
            {
                UniTaskCompletionSource exit = new UniTaskCompletionSource();
                UniTaskCompletionSource cover = new UniTaskCompletionSource();
                fixture.Splash.Exit = token => exit.Task;
                fixture.Transition.Cover = token => cover.Task;
                InvalidOperationException failure = new InvalidOperationException("splash exit failure");
                Task run = fixture.EnterLoading.ExecuteAsync(fixture.Context).AsTask();

                try
                {
                    exit.TrySetException(failure);
                    Assert.That(run.IsCompleted, Is.False);
                    Assert.That(fixture.Calls, Is.EqualTo(new[] { "ready", "exit", "cover" }));
                    cover.TrySetResult();
                    Assert.That(await AsyncAssert.ThrowsAsync<InvalidOperationException>(() => run), Is.SameAs(failure));
                    Assert.That(fixture.Calls, Is.EqualTo(new[] { "ready", "exit", "cover" }));
                }
                finally
                {
                    exit.TrySetResult();
                    cover.TrySetResult();
                    await ObserveCompletionAsync(run);
                }
            }
        }

        [Test]
        public async Task EnterLoading_WhenSplashNotLoaded_CompletesWithoutSplashService()
        {
            using (StepFixture fixture = new StepFixture(false))
            {
                await fixture.EnterLoading.ExecuteAsync(fixture.Context).AsTask();
                Assert.That(fixture.Calls, Is.EqualTo(new[] { "ready", "cover", "activate", "show", "reveal" }));
            }
        }

        // The step waits one frame; Edit Mode has no frames unless the player loop is queued.
        private static async Task AwaitWithEditorFramesAsync(Task task)
        {
            while (!task.IsCompleted)
            {
                UnityEditor.EditorApplication.QueuePlayerLoopUpdate();
                await Task.Delay(10);
            }

            await task;
        }

        private static async Task ObserveCompletionAsync(Task task)
        {
            try
            {
                await task;
            }
            catch (Exception)
            {
                // Assertions own the expected outcome; cleanup only waits for settlement.
            }
        }

        private sealed class StepFixture : IDisposable
        {
            public List<string> Calls { get; } = new List<string>();
            public RecordingSplash Splash { get; }
            public RecordingTransition Transition { get; }
            public PlaySplashEnterGameFlowStep EnterSplash { get; }
            public EnterLoadingGameFlowStep EnterLoading { get; }
            public GameFlowContext Context { get; }
            private readonly TransitionConfig _config;

            public StepFixture(bool hasSplash = true)
            {
                EnterLoading = Object.Instantiate(AssetDatabase.LoadAssetAtPath<EnterLoadingGameFlowStep>(LoadingStepPath));
                EnterSplash = ScriptableObject.CreateInstance<PlaySplashEnterGameFlowStep>();
                _config = ScriptableObject.CreateInstance<TransitionConfig>();
                Splash = new RecordingSplash(Calls);
                Transition = new RecordingTransition(Calls);
                var services = new Dictionary<Type, object>
                {
                    { typeof(ISceneService), new RecordingScenes(Calls, hasSplash) },
                    { typeof(ILoadingFlow), new RecordingLoading(Calls) },
                    { typeof(ITransitionService), Transition },
                    { typeof(TransitionConfig), _config }
                };
                if (hasSplash)
                {
                    services.Add(typeof(ISplashFlow), Splash);
                }

                Context = new GameFlowContext(new TestServices(services));
            }

            public void Dispose()
            {
                Object.DestroyImmediate(EnterLoading);
                Object.DestroyImmediate(EnterSplash);
                Object.DestroyImmediate(_config);
            }
        }

        private sealed class TestServices : IServiceProvider
        {
            private readonly Dictionary<Type, object> _services;

            public TestServices(Dictionary<Type, object> services)
            {
                _services = services;
            }

            public object GetService(Type serviceType) => _services.TryGetValue(serviceType, out object service) ? service : null;
        }

        private sealed class RecordingSplash : ISplashFlow
        {
            private readonly List<string> _calls;
            public Func<CancellationToken, UniTask> Enter { get; set; } = token => UniTask.CompletedTask;
            public Func<CancellationToken, UniTask> Exit { get; set; } = token => UniTask.CompletedTask;

            public RecordingSplash(List<string> calls) => _calls = calls;

            public UniTask PlayEnterAsync(CancellationToken cancellationToken = default)
            {
                _calls.Add("enter");
                return Enter(cancellationToken);
            }

            public UniTask PlayExitAsync(CancellationToken cancellationToken = default)
            {
                _calls.Add("exit");
                return Exit(cancellationToken);
            }
        }

        private sealed class RecordingTransition : ITransitionService
        {
            private readonly List<string> _calls;
            public Func<CancellationToken, UniTask> Cover { get; set; } = token => UniTask.CompletedTask;
            public UniTaskCompletionSource RevealStarted { get; } = new UniTaskCompletionSource();
            public bool IsCovered { get; private set; }
            public bool IsTransitioning => false;

            public RecordingTransition(List<string> calls) => _calls = calls;

            public UniTask CoverAsync(CancellationToken cancellationToken = default) => CoverAsync(0f, cancellationToken);

            public async UniTask CoverAsync(float duration, CancellationToken cancellationToken = default)
            {
                _calls.Add("cover");
                await Cover(cancellationToken);
                IsCovered = true;
            }

            public UniTask RevealAsync(CancellationToken cancellationToken = default) => RevealAsync(0f, cancellationToken);

            public UniTask RevealAsync(float duration, CancellationToken cancellationToken = default)
            {
                _calls.Add("reveal");
                IsCovered = false;
                RevealStarted.TrySetResult();
                return UniTask.CompletedTask;
            }

            public void SetCoveredImmediate() => IsCovered = true;
            public void SetRevealedImmediate() => IsCovered = false;
        }

        private sealed class RecordingLoading : ILoadingFlow
        {
            private readonly List<string> _calls;

            public RecordingLoading(List<string> calls) => _calls = calls;

            public UniTask WaitUntilReadyAsync(CancellationToken cancellationToken = default)
            {
                _calls.Add("ready");
                return UniTask.CompletedTask;
            }

            public UniTask ShowAsync(CancellationToken cancellationToken = default)
            {
                _calls.Add("show");
                return UniTask.CompletedTask;
            }

            public UniTask HideAsync(CancellationToken cancellationToken = default)
            {
                _calls.Add("hide");
                return UniTask.CompletedTask;
            }

            public void ReportProgress(float progress, string message = null) { }

            public UniTask RunAsync(Func<CancellationToken, UniTask> operation, CancellationToken cancellationToken = default)
                => operation(cancellationToken);
        }

        private sealed class RecordingScenes : ISceneService
        {
            public SceneState GetState(string sceneId)
            {
                return IsEntered(sceneId) ? SceneState.Entered
                    : IsInitialized(sceneId) ? SceneState.Initialized
                    : IsContentActivated(sceneId) ? SceneState.ContentActivated
                    : IsLoaded(sceneId) ? SceneState.Loaded
                    : SceneState.Unloaded;
            }

            public IReadOnlyList<string> LoadedSceneIds => Array.Empty<string>();

            public string ActiveSceneId => null;

#pragma warning disable CS0067
            public event Action<SceneStateChange> SceneStateChanged;
            public event Action<string> ActiveSceneChanged;
#pragma warning restore CS0067

            private readonly List<string> _calls;
            private bool _hasSplash;

            public RecordingScenes(List<string> calls, bool hasSplash)
            {
                _calls = calls;
                _hasSplash = hasSplash;
            }

            public bool IsLoaded(string sceneId) => _hasSplash;
            public bool IsContentActivated(string sceneId) => true;
            public bool IsInitialized(string sceneId) => true;
            public bool IsEntered(string sceneId) => true;
            public Task LoadAsync(SceneRequest request, CancellationToken cancellationToken = default) => throw new NotSupportedException();
            public Task ActivateContentAsync(string sceneId, CancellationToken cancellationToken = default) => throw new NotSupportedException();

            public Task SetAsActiveSceneAsync(string sceneId, CancellationToken cancellationToken = default)
            {
                _calls.Add("activate");
                return Task.CompletedTask;
            }

            public Task PrepareAsync(string sceneId, bool setAsActiveScene, CancellationToken cancellationToken = default)
                => throw new NotSupportedException();

            public Task UnloadAsync(string sceneId, CancellationToken cancellationToken = default)
            {
                _calls.Add("unload");
                _hasSplash = false;
                return Task.CompletedTask;
            }
        }
    }
}
