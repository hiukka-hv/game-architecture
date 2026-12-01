using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.Lifecycle;
using UnityArchitect.Systems.Audio;
using UnityArchitect.Systems.Resource;
using UnityArchitect.Systems.Threading;

namespace UnityArchitect.Platforms.Unity.Audio.Tests
{
    public sealed class AudioMusicPlayerTests
    {
        private const string FirstKey = "test/music-first";
        private const string SecondKey = "test/music-second";
        private GameObject _hostObject;
        private AudioSource _source;
        private AudioClip _clip;
        private IServiceScope _scope;
        private IAudioService _audio;
        private TestResources _resources;
        private TestDispatcher _dispatcher;
        private bool _originalPause;
        private TestLifecycle _lifecycle;
        private CancellationTokenSource _fadeCancellation;
        private Task _fadeTask;

        [SetUp]
        public void SetUp()
        {
            _originalPause = AudioListener.pause;
            AudioListener.pause = false;
            _scope = null;
            _fadeTask = null;
            _fadeCancellation = new CancellationTokenSource();
            _hostObject = new GameObject(nameof(AudioMusicPlayerTests));
            UnityAudioHost host = _hostObject.AddComponent<UnityAudioHost>();
            using (SerializedObject serialized = new SerializedObject(host))
            {
                serialized.FindProperty("prewarmedSfxSources").intValue = 0;
                serialized.FindProperty("retainedSfxSources").intValue = 0;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }

            _clip = AudioClip.Create("MusicOwnershipTestClip", 441, 1, 44100, false);
            _dispatcher = new TestDispatcher();
            ServiceCollection services = new ServiceCollection();
            services.AddSingleton<IMainThreadDispatcher>(_dispatcher);
            _lifecycle = new TestLifecycle();
            services.AddSingleton<IUnityLifecycle>(_lifecycle);
            services.AddAudioServices().AddUnityAudio(host);
            host.Initialize();
            _source = host.MusicSource;
            _resources = new TestResources(_clip, _source);
            services.AddSingleton<IResourceService>(_resources);
            _scope = services.BuildScope(new EmptyProvider());
            _audio = (IAudioService)_scope.GetService(typeof(IAudioService));
            Assert.That(_audio, Is.Not.Null);
        }

        [TearDown]
        public async Task TearDown()
        {
            try
            {
                _fadeCancellation?.Cancel();
                if (_fadeTask != null)
                {
                    await ObserveFailureAsync(_fadeTask);
                }

                DisposeScope();
            }
            finally
            {
                try
                {
                    _fadeCancellation?.Dispose();
                    if (_hostObject != null)
                    {
                        UnityEngine.Object.DestroyImmediate(_hostObject);
                    }

                    if (_clip != null)
                    {
                        UnityEngine.Object.DestroyImmediate(_clip);
                    }
                }
                finally
                {
                    AudioListener.pause = _originalPause;
                }
            }
        }

        [Test]
        public async Task LoadFailure_ReleasesOperationGate()
        {
            InvalidOperationException expected = new InvalidOperationException("Injected load failure.");
            _resources.NextLoadFailure = expected;

            Assert.That(await ObserveFailureAsync(_audio.PlayMusicAsync(FirstKey)), Is.SameAs(expected));
            await AssertNextStopCompletes();
        }

        [Test]
        public async Task PendingReleaseFailure_ReleasesOperationGate()
        {
            _resources.ReturnNullClip = true;
            _resources.NextReleaseFailure = new InvalidOperationException("Injected release failure.");

            Assert.That(await ObserveFailureAsync(_audio.PlayMusicAsync(FirstKey)), Is.InstanceOf<AggregateException>());
            Assert.That(_resources.Handles[0].ReleaseCount, Is.EqualTo(1));
            await AssertNextStopCompletes();
        }

        [Test]
        public async Task CancelAfterLoadBeforeCommit_ReleasesPendingHandle()
        {
            using (CancellationTokenSource cancellation = new CancellationTokenSource())
            {
                _resources.AfterLoad = cancellation.Cancel;
                Task operation = _audio.PlayMusicAsync(FirstKey, cancellationToken: cancellation.Token);
                Assert.That(await ObserveFailureAsync(operation), Is.InstanceOf<OperationCanceledException>());
                Assert.That(_resources.Handles[0].ReleaseCount, Is.EqualTo(1));
                Assert.That(_source.clip, Is.Null);
                await AssertNextStopCompletes();
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task CommitFailure_ReleasesPendingOrCommittedHandle(bool afterCommit)
        {
            InvalidOperationException expected = new InvalidOperationException("Injected commit failure.");
            _dispatcher.CommitFailure = expected;
            _dispatcher.FailAfterCommit = afterCommit;

            Assert.That(await ObserveFailureAsync(_audio.PlayMusicAsync(FirstKey)), Is.SameAs(expected));
            Assert.That(_resources.Handles[0].ReleaseCount, Is.EqualTo(1));
            Assert.That(_resources.Handles[0].DetachedAtRelease, Is.True);
            Assert.That(_source.clip, Is.Null);
            await AssertNextStopCompletes();
        }

        [Test]
        public async Task SuccessfulCommit_RetainsHandleUntilStop()
        {
            await _audio.PlayMusicAsync(FirstKey);
            Assert.That(_resources.Handles[0].ReleaseCount, Is.Zero);
            Assert.That(_source.clip, Is.SameAs(_clip));
            await _audio.StopMusicAsync();
            Assert.That(_resources.Handles[0].ReleaseCount, Is.EqualTo(1));
            Assert.That(_resources.Handles[0].DetachedAtRelease, Is.True);
        }

        [Test]
        public async Task ReplaceTrack_ReleasesOnlyPreviousHandle()
        {
            await _audio.PlayMusicAsync(FirstKey);
            await _audio.PlayMusicAsync(SecondKey);

            Assert.That(_resources.Handles.Count, Is.EqualTo(2));
            Assert.That(_resources.Handles[0].ReleaseCount, Is.EqualTo(1));
            Assert.That(_resources.Handles[0].DetachedAtRelease, Is.True);
            Assert.That(_resources.Handles[1].ReleaseCount, Is.Zero);
            Assert.That(_source.clip, Is.SameAs(_clip));
        }

        [Test]
        public async Task Stop_DetachesSourceBeforeResourceRelease()
        {
            await _audio.PlayMusicAsync(FirstKey);
            await _audio.StopMusicAsync();

            Assert.That(_source.clip, Is.Null);
            Assert.That(_resources.Handles[0].DetachedAtRelease, Is.True);
            Assert.That(_resources.Handles[0].ReleaseCount, Is.EqualTo(1));
        }

        [Test]
        public async Task CommitAndCleanupFailure_PreservesBothExceptions()
        {
            InvalidOperationException commitFailure = new InvalidOperationException("Injected commit failure.");
            InvalidOperationException releaseFailure = new InvalidOperationException("Injected release failure.");
            _dispatcher.CommitFailure = commitFailure;
            _dispatcher.FailAfterCommit = true;
            _resources.NextReleaseFailure = releaseFailure;

            Exception failure = await ObserveFailureAsync(_audio.PlayMusicAsync(FirstKey));
            Assert.That(failure, Is.InstanceOf<AggregateException>());
            AggregateException aggregate = (AggregateException)failure;
            Assert.That(aggregate.InnerExceptions.Count, Is.EqualTo(2));
            Assert.That(aggregate.InnerExceptions[0], Is.SameAs(commitFailure));
            Assert.That(aggregate.InnerExceptions[1], Is.SameAs(releaseFailure));
            Assert.That(_resources.Handles[0].DetachedAtRelease, Is.True);
            await AssertNextStopCompletes();
        }

        [Test]
        public async Task StopReleaseFailure_DisposalDoesNotReleaseAgain()
        {
            await _audio.PlayMusicAsync(FirstKey);
            InvalidOperationException expected = new InvalidOperationException("Injected release failure.");
            TestHandle handle = _resources.Handles[0];
            handle.ReleaseFailure = expected;

            Assert.That(await ObserveFailureAsync(_audio.StopMusicAsync()), Is.SameAs(expected));
            Assert.That(handle.DetachedAtRelease, Is.True);
            DisposeScope();
            Assert.That(handle.ReleaseCount, Is.EqualTo(1));
        }

        [Test]
        public async Task FadeInCancellation_RollsBackTrackAndReleasesGate()
        {
            StartFadeIn();
            _fadeCancellation.Cancel();

            Assert.That(await ObserveFailureAsync(_fadeTask), Is.InstanceOf<OperationCanceledException>());
            Assert.That(_resources.Handles[0].ReleaseCount, Is.EqualTo(1));
            Assert.That(_source.clip, Is.Null);
            await AssertNextStopCompletes();
        }

        [Test]
        public async Task FadeInitializationDispatchFailure_DoesNotLeaveStaleFade()
        {
            InvalidOperationException failure = new InvalidOperationException("Injected fade initialization failure.");
            _dispatcher.CommitFailure = failure;
            _dispatcher.SkipCancelableActions = 1;
            _dispatcher.FailAfterCommit = true;
            _fadeTask = _audio.PlayMusicAsync(FirstKey, new MusicPlayOptions(fadeDuration: 1f), _fadeCancellation.Token);

            Assert.That(await ObserveFailureAsync(_fadeTask), Is.SameAs(failure));
            Assert.That(_resources.Handles[0].ReleaseCount, Is.EqualTo(1));

            _fadeTask = _audio.PlayMusicAsync(SecondKey, new MusicPlayOptions(fadeDuration: 1f), _fadeCancellation.Token);
            Assert.That(_fadeTask.IsCompleted, Is.False);
            _fadeCancellation.Cancel();
            Assert.That(await ObserveFailureAsync(_fadeTask), Is.InstanceOf<OperationCanceledException>());
        }

        [Test]
        public async Task DestroyedSourceDuringFade_FaultsOperationAndReleasesHandle()
        {
            StartFadeIn();
            UnityEngine.Object.DestroyImmediate(_source);
            _lifecycle.RaiseUpdated();

            Assert.That(await ObserveFailureAsync(_fadeTask), Is.InstanceOf<InvalidOperationException>());
            Assert.That(_resources.Handles[0].ReleaseCount, Is.EqualTo(1));
            await AssertNextStopCompletes();
        }

        [Test]
        public async Task DestroyedSourceWithoutFade_ReleasesOwnedHandle()
        {
            await _audio.PlayMusicAsync(FirstKey);
            UnityEngine.Object.DestroyImmediate(_source);
            _lifecycle.RaiseUpdated();
            _lifecycle.RaiseUpdated();

            Assert.That(_resources.Handles[0].ReleaseCount, Is.EqualTo(1));
            await AssertNextStopCompletes();
        }

        [Test]
        public async Task DisposeDuringFade_EndsOperationAndReleasesHandle()
        {
            StartFadeIn();
            DisposeScope();

            Exception failure = await ObserveFailureAsync(_fadeTask);
            Assert.That(failure is OperationCanceledException || failure is ObjectDisposedException, Is.True);
            Assert.That(_resources.Handles[0].ReleaseCount, Is.EqualTo(1));
        }

        [Test]
        public async Task FadeCancellationAndResourceReleaseFailure_PreservesBothExceptions()
        {
            StartFadeIn();
            InvalidOperationException releaseFailure = new InvalidOperationException("Injected rollback failure.");
            _resources.Handles[0].ReleaseFailure = releaseFailure;
            _fadeCancellation.Cancel();

            Exception failure = await ObserveFailureAsync(_fadeTask);
            Assert.That(failure, Is.InstanceOf<AggregateException>());
            AggregateException aggregate = (AggregateException)failure;
            Assert.That(aggregate.InnerExceptions[0], Is.InstanceOf<OperationCanceledException>());
            Assert.That(aggregate.InnerExceptions[1], Is.SameAs(releaseFailure));
            Assert.That(_resources.Handles[0].ReleaseCount, Is.EqualTo(1));
            await AssertNextStopCompletes();
        }

        [Test]
        public async Task FadeCompletion_RetainsTrackWithoutExtraCleanupDispatch()
        {
            // Completion uses actual Unity unscaled frame time; verify in R09.
            _fadeTask = _audio.PlayMusicAsync(FirstKey, new MusicPlayOptions(fadeDuration: float.Epsilon), _fadeCancellation.Token);
            Assert.That(_fadeTask.IsCompleted, Is.False);
            int before = _dispatcher.UncancelableActions;
            for (int frame = 0; frame < 60 && !_fadeTask.IsCompleted; frame++)
            {
                _lifecycle.RaiseUpdated();
                await Task.Yield();
            }

            Assert.That(_fadeTask.IsCompleted, Is.True, "Unity must supply a positive frame delta and run the continuation.");
            await _fadeTask;
            Assert.That(_source.volume, Is.EqualTo(1f).Within(0.001f));
            Assert.That(_resources.Handles[0].ReleaseCount, Is.Zero);
            Assert.That(_dispatcher.UncancelableActions, Is.EqualTo(before));
        }

        [Test]
        public async Task FadeOutCancellation_RestoresPreviousVolume()
        {
            await _audio.PlayMusicAsync(FirstKey, new MusicPlayOptions(volume: 0.6f));
            if (!_source.isPlaying)
            {
                Assert.Ignore("Requires active Unity audio playback; verify in Play Mode at R09.");
            }

            _fadeTask = _audio.StopMusicAsync(10f, _fadeCancellation.Token);
            Assert.That(_fadeTask.IsCompleted, Is.False);
            _lifecycle.RaiseUpdated();
            _fadeCancellation.Cancel();

            Assert.That(await ObserveFailureAsync(_fadeTask), Is.InstanceOf<OperationCanceledException>());
            Assert.That(_source.volume, Is.EqualTo(0.6f).Within(0.001f));
            Assert.That(_source.clip, Is.SameAs(_clip));
            Assert.That(_resources.Handles[0].ReleaseCount, Is.Zero);
        }

        [Test]
        public async Task CanceledStopBeforeReleaseCommit_PreservesTrack()
        {
            await _audio.PlayMusicAsync(FirstKey);
            _dispatcher.BeforeUncancelableAction = _fadeCancellation.Cancel;
            _fadeTask = _audio.StopMusicAsync(cancellationToken: _fadeCancellation.Token);

            Assert.That(await ObserveFailureAsync(_fadeTask), Is.InstanceOf<OperationCanceledException>());
            Assert.That(_source.clip, Is.SameAs(_clip));
            Assert.That(_resources.Handles[0].ReleaseCount, Is.Zero);
        }

        [Test]
        public async Task ListenerPaused_RetainsCommittedMusicHandle()
        {
            await _audio.PlayMusicAsync(FirstKey);
            AudioListener.pause = true;
            _lifecycle.RaiseUpdated();

            Assert.That(_resources.Handles[0].ReleaseCount, Is.Zero);
            Assert.That(_source.clip, Is.SameAs(_clip));
        }

        [Test]
        public async Task PlayWhileListenerPaused_CommitsTrack()
        {
            AudioListener.pause = true;
            await _audio.PlayMusicAsync(FirstKey);

            Assert.That(_source.clip, Is.SameAs(_clip));
            Assert.That(_source.volume, Is.EqualTo(1f).Within(0.001f));
            Assert.That(_resources.Handles[0].ReleaseCount, Is.Zero);
            Assert.That(AudioListener.pause, Is.True);
        }

        [Test]
        public async Task StopWhileListenerPaused_ReleasesTrack()
        {
            AudioListener.pause = true;
            await _audio.PlayMusicAsync(FirstKey);
            await _audio.StopMusicAsync();

            Assert.That(_source.clip, Is.Null);
            Assert.That(_resources.Handles[0].ReleaseCount, Is.EqualTo(1));
            Assert.That(AudioListener.pause, Is.True);
        }

        [Test]
        public async Task ReplaceWhileListenerPaused_TransfersOwnership()
        {
            AudioListener.pause = true;
            await _audio.PlayMusicAsync(FirstKey);
            await _audio.PlayMusicAsync(SecondKey);

            Assert.That(_resources.Handles.Count, Is.EqualTo(2));
            Assert.That(_resources.Handles[0].ReleaseCount, Is.EqualTo(1));
            Assert.That(_resources.Handles[0].DetachedAtRelease, Is.True);
            Assert.That(_resources.Handles[1].ReleaseCount, Is.Zero);
            Assert.That(_source.clip, Is.SameAs(_clip));
        }

        [Test]
        public async Task CancelFadeOutWhileListenerPaused_RetainsTrackAndVolume()
        {
            await _audio.PlayMusicAsync(FirstKey, new MusicPlayOptions(volume: 0.6f));
            AudioListener.pause = true;
            _source.Stop();
            _fadeTask = _audio.StopMusicAsync(10f, _fadeCancellation.Token);

            Assert.That(_fadeTask.IsCompleted, Is.False);
            Assert.That(_resources.Handles[0].ReleaseCount, Is.Zero);
            _fadeCancellation.Cancel();

            Assert.That(await ObserveFailureAsync(_fadeTask), Is.InstanceOf<OperationCanceledException>());
            Assert.That(_source.volume, Is.EqualTo(0.6f).Within(0.001f));
            Assert.That(_source.clip, Is.SameAs(_clip));
            Assert.That(_resources.Handles[0].ReleaseCount, Is.Zero);
        }

        [Test]
        public async Task DestroySourceWhileListenerPaused_ReleasesTrack()
        {
            AudioListener.pause = true;
            await _audio.PlayMusicAsync(FirstKey);
            UnityEngine.Object.DestroyImmediate(_source);
            _lifecycle.RaiseUpdated();

            Assert.That(_resources.Handles[0].ReleaseCount, Is.EqualTo(1));
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task FadeWhileListenerPaused_CompletesWithLifecycleUpdates(bool fadeOut)
        {
            AudioListener.pause = true;
            if (fadeOut)
            {
                await _audio.PlayMusicAsync(FirstKey);
                _source.Stop();
                _fadeTask = _audio.StopMusicAsync(float.Epsilon, _fadeCancellation.Token);
            }
            else
            {
                _fadeTask = _audio.PlayMusicAsync(FirstKey, new MusicPlayOptions(fadeDuration: float.Epsilon), _fadeCancellation.Token);
            }

            Assert.That(_fadeTask.IsCompleted, Is.False);
            for (int frame = 0; frame < 60 && !_fadeTask.IsCompleted; frame++)
            {
                _lifecycle.RaiseUpdated();
                await Task.Yield();
            }

            Assert.That(_fadeTask.IsCompleted, Is.True, "Unity must supply a positive frame delta and run the continuation.");
            await _fadeTask;
            Assert.That(AudioListener.pause, Is.True);
            Assert.That(_resources.Handles[0].ReleaseCount, Is.EqualTo(fadeOut ? 1 : 0));
            Assert.That(_source.volume, Is.EqualTo(fadeOut ? 0f : 1f).Within(0.001f));
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task InvalidOrIgnoringPausedSource_SkipsFadeOut(bool ignoreListenerPause)
        {
            await _audio.PlayMusicAsync(FirstKey);
            AudioListener.pause = true;
            _source.Stop();
            if (ignoreListenerPause)
            {
                _source.ignoreListenerPause = true;
            }
            else
            {
                _source.enabled = false;
            }

            _fadeTask = _audio.StopMusicAsync(10f, _fadeCancellation.Token);
            Assert.That(_fadeTask.IsCompleted, Is.True);
            await _fadeTask;
            Assert.That(_resources.Handles[0].ReleaseCount, Is.EqualTo(1));
        }

        private void StartFadeIn()
        {
            _fadeTask = _audio.PlayMusicAsync(FirstKey, new MusicPlayOptions(fadeDuration: 1f), _fadeCancellation.Token);
            Assert.That(_fadeTask.IsCompleted, Is.False);
            Assert.That(_source.clip, Is.SameAs(_clip));
        }

        private async Task AssertNextStopCompletes()
        {
            Task stop = _audio.StopMusicAsync();
            Assert.That(stop.IsCompleted, Is.True, "An immediate stop must not wait on a leaked operation gate.");
            await stop;
        }

        private void DisposeScope()
        {
            IServiceScope scope = _scope;
            _scope = null;
            scope?.Dispose();
        }

        private static async Task<Exception> ObserveFailureAsync(Task task)
        {
            try
            {
                await task;
                return null;
            }
            catch (Exception exception)
            {
                return exception;
            }
        }

        private sealed class EmptyProvider : IServiceProvider
        {
            public object GetService(Type serviceType) => null;
        }

        private sealed class TestResources : IResourceService
        {
            private readonly AudioClip _clip;
            private readonly AudioSource _source;
            public List<TestHandle> Handles { get; } = new List<TestHandle>();
            public bool ReturnNullClip { get; set; }
            public Exception NextLoadFailure { get; set; }
            public Exception NextReleaseFailure { get; set; }
            public Action AfterLoad { get; set; }

            public TestResources(AudioClip clip, AudioSource source)
            {
                _clip = clip;
                _source = source;
            }

            public Task<IResourceHandle<TResource>> LoadAsync<TResource>(string key, CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (NextLoadFailure != null)
                {
                    Exception failure = NextLoadFailure;
                    NextLoadFailure = null;
                    return Task.FromException<IResourceHandle<TResource>>(failure);
                }

                TestHandle handle = new TestHandle(key, ReturnNullClip ? null : _clip, _source)
                {
                    ReleaseFailure = NextReleaseFailure
                };
                NextReleaseFailure = null;
                ReturnNullClip = false;
                Handles.Add(handle);
                Action afterLoad = AfterLoad;
                AfterLoad = null;
                afterLoad?.Invoke();
                return Task.FromResult((IResourceHandle<TResource>)(object)handle);
            }
        }

        private sealed class TestHandle : IResourceHandle<AudioClip>
        {
            private readonly AudioClip _clip;
            private readonly AudioSource _source;
            public string Key { get; }
            public Type ResourceType => typeof(AudioClip);
            public int ReleaseCount { get; private set; }
            public bool IsReleased => ReleaseCount != 0;
            public bool DetachedAtRelease { get; private set; }
            public Exception ReleaseFailure { get; set; }
            public AudioClip Value => !IsReleased ? _clip : throw new ObjectDisposedException(nameof(TestHandle));
            object IResourceHandle.Value => Value;

            public TestHandle(string key, AudioClip clip, AudioSource source)
            {
                Key = key;
                _clip = clip;
                _source = source;
            }

            public void Release()
            {
                ReleaseCount++;
                DetachedAtRelease = _source == null || _source.clip == null;
                if (ReleaseFailure != null)
                {
                    throw ReleaseFailure;
                }
            }

            public void Dispose() => Release();
        }

        private sealed class TestDispatcher : IMainThreadDispatcher
        {
            private readonly int _mainThreadId = Thread.CurrentThread.ManagedThreadId;
            public bool IsMainThread => Thread.CurrentThread.ManagedThreadId == _mainThreadId;
            public Exception CommitFailure { get; set; }
            public bool FailAfterCommit { get; set; }
            public int SkipCancelableActions { get; set; }
            public int UncancelableActions { get; private set; }
            public Action BeforeUncancelableAction { get; set; }

            public bool TryPost(Action action)
            {
                Assert.That(IsMainThread, Is.True);
                action();
                return true;
            }

            public void Post(Action action) => TryPost(action);

            public Task InvokeAsync(Action action, CancellationToken cancellationToken = default)
            {
                Assert.That(IsMainThread, Is.True);
                try
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    Exception failure = null;
                    if (!cancellationToken.CanBeCanceled)
                    {
                        UncancelableActions++;
                        Action beforeAction = BeforeUncancelableAction;
                        BeforeUncancelableAction = null;
                        beforeAction?.Invoke();
                    }
                    else if (SkipCancelableActions > 0)
                    {
                        SkipCancelableActions--;
                    }
                    else
                    {
                        failure = CommitFailure;
                    }
                    if (failure != null)
                    {
                        CommitFailure = null;
                        if (!FailAfterCommit)
                        {
                            throw failure;
                        }
                    }

                    action();
                    if (failure != null)
                    {
                        throw failure;
                    }

                    return Task.CompletedTask;
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    return Task.FromCanceled(cancellationToken);
                }
                catch (Exception exception)
                {
                    return Task.FromException(exception);
                }
            }

            public Task<TResult> InvokeAsync<TResult>(Func<TResult> function, CancellationToken cancellationToken = default)
            {
                Assert.That(IsMainThread, Is.True);
                try
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    return Task.FromResult(function());
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    return Task.FromCanceled<TResult>(cancellationToken);
                }
                catch (Exception exception)
                {
                    return Task.FromException<TResult>(exception);
                }
            }
        }

        private sealed class TestLifecycle : IUnityLifecycle
        {
            public bool HasFocus => true;
            public bool IsPaused => false;
            public bool IsQuitting => false;
            public event Action Updated;
            public void RaiseUpdated() => Updated?.Invoke();
            public event Action LateUpdated { add { } remove { } }
            public event Action FixedUpdated { add { } remove { } }
            public event Action<bool> FocusChanged { add { } remove { } }
            public event Action<bool> PauseChanged { add { } remove { } }
            public event Action LowMemory { add { } remove { } }
            public event Action Quitting { add { } remove { } }
        }
    }
}
