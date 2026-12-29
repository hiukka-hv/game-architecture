using System;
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
    public sealed class AudioSfxPlaybackTests
    {
        private const string ClipKey = "test/sfx-cleanup";
        private GameObject _hostObject;
        private AudioClip _clip;
        private IServiceScope _scope;
        private IAudioService _audio;
        private IAudioSfxBank _bank;
        private TestLifecycle _lifecycle;
        private TestResources _resources;
        private TestDispatcher _dispatcher;
        private CancellationTokenSource _cancellation;
        private Task _playback;
        private bool _originalListenerPause;

        [SetUp]
        public void SetUp()
        {
            _originalListenerPause = AudioListener.pause;
            AudioListener.pause = false;
            _playback = null;
            _scope = null;
            _hostObject = new GameObject(nameof(AudioSfxPlaybackTests));
            UnityAudioHost host = _hostObject.AddComponent<UnityAudioHost>();
            using (SerializedObject serialized = new SerializedObject(host))
            {
                serialized.FindProperty("prewarmedSfxSources").intValue = 0;
                serialized.FindProperty("retainedSfxSources").intValue = 1;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }

            _clip = AudioClip.Create("SfxCleanupTestClip", 441, 1, 44100, false);
            _resources = new TestResources(_clip, host);
            _dispatcher = new TestDispatcher();
            _lifecycle = new TestLifecycle();
            _cancellation = new CancellationTokenSource();

            ServiceCollection services = new ServiceCollection();
            services.AddSingleton<IResourceService>(_resources);
            services.AddSingleton<IMainThreadDispatcher>(_dispatcher);
            services.AddSingleton<IUnityLifecycle>(_lifecycle);
            services.AddAudioServices().AddUnityAudio(host);
            _scope = services.BuildScope(new EmptyProvider());
            _audio = (IAudioService)_scope.GetService(typeof(IAudioService));
            _bank = (IAudioSfxBank)_scope.GetService(typeof(IAudioSfxBank));
        }

        [TearDown]
        public async Task TearDown()
        {
            try
            {
                _cancellation?.Cancel();
                if (_playback != null)
                {
                    _lifecycle.RaiseUpdated();
                    await ObserveFailureAsync(_playback);
                }
            }
            finally
            {
                try
                {
                    // Destroy scene objects before pool disposal to avoid delayed Destroy in Edit Mode.
                    if (_hostObject != null)
                    {
                        UnityEngine.Object.DestroyImmediate(_hostObject);
                    }

                    _scope?.Dispose();
                }
                finally
                {
                    try
                    {
                        _cancellation?.Dispose();
                        if (_clip != null)
                        {
                            UnityEngine.Object.DestroyImmediate(_clip);
                        }
                    }
                    finally
                    {
                        AudioListener.pause = _originalListenerPause;
                    }
                }
            }
        }

        [Test]
        public async Task Complete_DetachesSourceBeforeResourceRelease()
        {
            StartPlayback();
            StopAndTick();
            await _playback;
            AssertReleasedAndDetached();
        }

        [Test]
        public async Task Pitch_ReusedSource_ReturnsToTheClipsOwnPitch()
        {
            _playback = _audio.PlaySfxAsync(ClipKey, new SfxPlayOptions(pitch: 1.5f), _cancellation.Token);
            AudioSource source = GetSource();
            Assert.That(source.pitch, Is.EqualTo(1.5f));
            StopAndTick();
            await _playback;

            StartPlayback();
            Assert.That(GetSource(), Is.SameAs(source));
            Assert.That(source.pitch, Is.EqualTo(1f));
        }

        [Test]
        public async Task Cancel_CommittedPlayback_ReturnsSourceAndResidentLease()
        {
            await _bank.PreloadSfxAsync(ClipKey);
            StartPlayback();
            _bank.ReleasePreloadedSfx(ClipKey);
            Assert.That(_resources.Last.ReleaseCount, Is.Zero);

            _cancellation.Cancel();
            _lifecycle.RaiseUpdated();
            Assert.That(await ObserveFailureAsync(_playback), Is.InstanceOf<OperationCanceledException>());
            AssertReleasedAndDetached();
            Assert.That(GetSource().gameObject.activeSelf, Is.False);
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task CommitFailure_ReleasesAcquiredResource(bool afterCommit)
        {
            InvalidOperationException expected = new InvalidOperationException("Injected commit failure.");
            if (afterCommit)
            {
                _dispatcher.AfterCommit = expected;
            }
            else
            {
                _dispatcher.BeforeCommit = expected;
            }

            _playback = _audio.PlaySfxAsync(ClipKey, cancellationToken: _cancellation.Token);
            Assert.That(await ObserveFailureAsync(_playback), Is.SameAs(expected));
            AssertReleasedAndDetached();
            if (afterCommit)
            {
                Assert.That(GetSource().gameObject.activeSelf, Is.False);
            }
        }

        [Test]
        public async Task ReleaseFailure_StillReturnsSourceAndPreservesFailure()
        {
            StartPlayback();
            InvalidOperationException expected = new InvalidOperationException("Injected resource release failure.");
            _resources.Last.ReleaseFailure = expected;
            StopAndTick();

            Assert.That(await ObserveFailureAsync(_playback), Is.SameAs(expected));
            AssertReleasedAndDetached();
            Assert.That(GetSource().gameObject.activeSelf, Is.False);
        }

        [Test]
        public async Task Cleanup_RepeatedTicksAndContinuation_ReleaseExactlyOnce()
        {
            StartPlayback();
            StopAndTick();
            _lifecycle.RaiseUpdated();
            await _playback;
            _lifecycle.RaiseUpdated();

            AssertReleasedAndDetached();
            Assert.That(GetSource().gameObject.activeSelf, Is.False);
        }

        [Test]
        public async Task CommitAndCleanupFailure_PreservesBothExceptions()
        {
            InvalidOperationException operationFailure = new InvalidOperationException("Injected commit failure.");
            InvalidOperationException releaseFailure = new InvalidOperationException("Injected release failure.");
            _dispatcher.AfterCommit = operationFailure;
            _resources.NextReleaseFailure = releaseFailure;
            _playback = _audio.PlaySfxAsync(ClipKey, cancellationToken: _cancellation.Token);

            Exception failure = await ObserveFailureAsync(_playback);
            Assert.That(failure, Is.InstanceOf<AggregateException>());
            AggregateException aggregate = (AggregateException)failure;
            Assert.That(aggregate.InnerExceptions.Count, Is.EqualTo(2));
            Assert.That(aggregate.InnerExceptions[0], Is.SameAs(operationFailure));
            Assert.That(aggregate.InnerExceptions[1], Is.SameAs(releaseFailure));
            AssertReleasedAndDetached();
        }

        [Test]
        public async Task CancelAndCleanupFailure_ReportsRecordedCleanupError()
        {
            StartPlayback();
            InvalidOperationException releaseFailure = new InvalidOperationException("Injected release failure.");
            _resources.Last.ReleaseFailure = releaseFailure;
            _cancellation.Cancel();
            _lifecycle.RaiseUpdated();

            Exception failure = await ObserveFailureAsync(_playback);
            Assert.That(failure, Is.InstanceOf<AggregateException>());
            AggregateException aggregate = (AggregateException)failure;
            Assert.That(aggregate.InnerExceptions.Count, Is.EqualTo(2));
            Assert.That(aggregate.InnerExceptions[0], Is.InstanceOf<OperationCanceledException>());
            Assert.That(aggregate.InnerExceptions[1], Is.SameAs(releaseFailure));
            AssertReleasedAndDetached();
        }

        [Test]
        public async Task TickCleanupCompleted_DoesNotDispatchCleanupAgain()
        {
            StartPlayback();
            int before = _dispatcher.CleanupInvocations;
            StopAndTick();
            await _playback;

            Assert.That(_dispatcher.CleanupInvocations, Is.EqualTo(before));
        }

        [Test]
        public void ListenerPaused_RetainsPlaybackEvenWhenNotPlaying()
        {
            StartPlayback();
            AudioListener.pause = true;
            GetSource().Stop();
            _lifecycle.RaiseUpdated();

            AssertPlaybackRetained();
        }

        [Test]
        public void StartWhileListenerPaused_RetainsPlayback()
        {
            AudioListener.pause = true;
            StartPlayback();
            _lifecycle.RaiseUpdated();

            AssertPlaybackRetained();
        }

        [Test]
        public async Task CancelWhileListenerPaused_ReleasesPlayback()
        {
            AudioListener.pause = true;
            StartPlayback();
            _cancellation.Cancel();
            _lifecycle.RaiseUpdated();

            Assert.That(await ObserveFailureAsync(_playback), Is.InstanceOf<OperationCanceledException>());
            AssertReleasedAndDetached();
        }

        [Test]
        public async Task DestroySourceWhileListenerPaused_ReleasesPlayback()
        {
            AudioListener.pause = true;
            StartPlayback();
            UnityEngine.Object.DestroyImmediate(GetSource().gameObject);
            _lifecycle.RaiseUpdated();
            await _playback;

            AssertReleasedAndDetached();
        }

        [Test]
        public async Task DisableSourceWhileListenerPaused_ReleasesPlayback()
        {
            AudioListener.pause = true;
            StartPlayback();
            GetSource().enabled = false;
            _lifecycle.RaiseUpdated();
            await _playback;

            AssertReleasedAndDetached();
        }

        [Test]
        public async Task ClearClipWhileListenerPaused_ReleasesPlayback()
        {
            AudioListener.pause = true;
            StartPlayback();
            GetSource().clip = null;
            _lifecycle.RaiseUpdated();
            await _playback;

            AssertReleasedAndDetached();
        }

        [Test]
        public async Task IgnoreListenerPause_StoppedSourceCompletesDuringSuspension()
        {
            StartPlayback();
            GetSource().ignoreListenerPause = true;
            AudioListener.pause = true;
            StopAndTick();
            await _playback;

            AssertReleasedAndDetached();
        }

        [Test]
        public async Task ResumeThenStop_CompletesPlaybackExactlyOnce()
        {
            StartPlayback();
            AudioListener.pause = true;
            GetSource().Stop();
            _lifecycle.RaiseUpdated();
            AssertPlaybackRetained();

            AudioListener.pause = false;
            StopAndTick();
            await _playback;
            _lifecycle.RaiseUpdated();

            AssertReleasedAndDetached();
        }

        private void AssertPlaybackRetained()
        {
            Assert.That(_playback.IsCompleted, Is.False);
            Assert.That(_resources.Last.ReleaseCount, Is.Zero);
            Assert.That(GetSource().clip, Is.SameAs(_clip));
        }

        private void AssertReleasedAndDetached()
        {
            Assert.That(_resources.Last.ReleaseCount, Is.EqualTo(1));
            Assert.That(_resources.Last.DetachedAtRelease, Is.True);
        }

        private void StartPlayback()
        {
            _playback = _audio.PlaySfxAsync(ClipKey, cancellationToken: _cancellation.Token);
            Assert.That(_playback.IsCompleted, Is.False);
            Assert.That(GetSource().clip, Is.SameAs(_clip));
        }

        private AudioSource GetSource()
        {
            AudioSource source = _hostObject.transform.GetChild(0).GetComponent<AudioSource>();
            Assert.That(source, Is.Not.Null);
            return source;
        }

        private void StopAndTick()
        {
            GetSource().Stop();
            _lifecycle.RaiseUpdated();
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
            public Task<bool> ExistsAsync<TResource>(string key, CancellationToken cancellationToken = default)
                => Task.FromResult(false);

            private readonly AudioClip _clip;
            private readonly UnityAudioHost _host;
            public TestHandle Last { get; private set; }
            public Exception NextReleaseFailure { get; set; }

            public TestResources(AudioClip clip, UnityAudioHost host)
            {
                _clip = clip;
                _host = host;
            }

            public Task<IResourceHandle<TResource>> LoadAsync<TResource>(string key, CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                Last = new TestHandle(key, _clip, _host) { ReleaseFailure = NextReleaseFailure };
                NextReleaseFailure = null;
                return Task.FromResult((IResourceHandle<TResource>)(object)Last);
            }
        }

        private sealed class TestHandle : IResourceHandle<AudioClip>
        {
            private readonly AudioClip _clip;
            private readonly UnityAudioHost _host;
            public string Key { get; }
            public Type ResourceType => typeof(AudioClip);
            public int ReleaseCount { get; private set; }
            public bool IsReleased => ReleaseCount != 0;
            public bool DetachedAtRelease { get; private set; }
            public Exception ReleaseFailure { get; set; }
            public AudioClip Value => !IsReleased ? _clip : throw new ObjectDisposedException(nameof(TestHandle));
            object IResourceHandle.Value => Value;

            public TestHandle(string key, AudioClip clip, UnityAudioHost host)
            {
                Key = key;
                _clip = clip;
                _host = host;
            }

            public void Release()
            {
                ReleaseCount++;
                DetachedAtRelease = true;
                if (_host != null)
                {
                    foreach (AudioSource source in _host.GetComponentsInChildren<AudioSource>(true))
                    {
                        if (source.clip == _clip)
                        {
                            DetachedAtRelease = false;
                        }
                    }
                }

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
            public Exception BeforeCommit { get; set; }
            public Exception AfterCommit { get; set; }
            public int CleanupInvocations { get; private set; }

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
                    if (!cancellationToken.CanBeCanceled)
                    {
                        CleanupInvocations++;
                        action();
                        return Task.CompletedTask;
                    }

                    Exception before = BeforeCommit;
                    BeforeCommit = null;
                    if (before != null)
                    {
                        throw before;
                    }

                    action();
                    Exception after = AfterCommit;
                    AfterCommit = null;
                    if (after != null)
                    {
                        throw after;
                    }

                    return Task.CompletedTask;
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
            public event Action LateUpdated { add { } remove { } }
            public event Action FixedUpdated { add { } remove { } }
            public event Action<bool> FocusChanged { add { } remove { } }
            public event Action<bool> PauseChanged { add { } remove { } }
            public event Action LowMemory { add { } remove { } }
            public event Action Quitting { add { } remove { } }

            public void RaiseUpdated() => Updated?.Invoke();
        }
    }
}
