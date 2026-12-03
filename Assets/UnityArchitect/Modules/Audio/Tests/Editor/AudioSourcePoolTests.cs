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
    public sealed class AudioSourcePoolTests
    {
        private const string ClipKey = "test/source-pool";
        private GameObject _hostObject;
        private UnityAudioHost _host;
        private AudioClip _clip;
        private IServiceScope _scope;
        private IAudioService _audio;
        private TestLifecycle _lifecycle;
        private bool _originalPause;
        private readonly List<Task> _playbacks = new List<Task>();

        [SetUp]
        public void SetUp()
        {
            _scope = null;
            _playbacks.Clear();
            _originalPause = AudioListener.pause;
            AudioListener.pause = true;
            _hostObject = new GameObject(nameof(AudioSourcePoolTests));
            _host = _hostObject.AddComponent<UnityAudioHost>();
            _clip = AudioClip.Create("SourcePoolTestClip", 441, 1, 44100, false);
            _lifecycle = new TestLifecycle();
        }

        [TearDown]
        public async Task TearDown()
        {
            try
            {
                try
                {
                    DisposeScope();
                }
                finally
                {
                    foreach (Task playback in _playbacks)
                    {
                        try
                        {
                            await playback;
                        }
                        catch (OperationCanceledException)
                        {
                        }
                        catch (ObjectDisposedException)
                        {
                        }
                    }
                }
            }
            finally
            {
                if (_hostObject != null)
                {
                    UnityEngine.Object.DestroyImmediate(_hostObject);
                }

                if (_clip != null)
                {
                    UnityEngine.Object.DestroyImmediate(_clip);
                }

                AudioListener.pause = _originalPause;
            }
        }

        [Test]
        public void Initialize_PrewarmsConfiguredCount()
        {
            Initialize(2, 3);
            Assert.That(GetSfxSources().Count, Is.EqualTo(2));
            Assert.That(_host.DescribeSources(), Does.Contain("retained idle 2"));
        }

        [Test]
        public async Task Rent_PrefersPrewarmedSource()
        {
            Initialize(1, 2);
            AudioSource prewarmed = GetSfxSources()[0];
            Task playback = Play();
            Assert.That(GetSfxSources().Count, Is.EqualTo(1));
            Assert.That(prewarmed.gameObject.activeSelf, Is.True);
            await CompleteAsync(prewarmed, playback);
        }

        [Test]
        public async Task Return_ReusesRetainedSource()
        {
            Initialize(0, 1);
            Task first = Play();
            AudioSource source = GetSfxSources()[0];
            await CompleteAsync(source, first);
            Assert.That(source.gameObject.activeSelf, Is.False);

            Task second = Play();
            Assert.That(GetSfxSources()[0], Is.SameAs(source));
            await CompleteAsync(source, second);
        }

        [Test]
        public void Prewarm_UsesDefaultSfxConfiguration()
        {
            Initialize(1, 1);
            AudioSource source = GetSfxSources()[0];
            AssertResetSource(source);
            Assert.That(source.gameObject.activeSelf, Is.False);
        }

        [Test]
        public async Task Return_RestoresSourceConfiguration()
        {
            Initialize(0, 1);
            Task playback = Play();
            AudioSource source = GetSfxSources()[0];
            source.loop = true;
            source.volume = 0.25f;
            source.pitch = 0.5f;
            source.transform.localPosition = Vector3.one;
            source.playOnAwake = true;
            source.spatialBlend = 1f;
            source.ignoreListenerPause = true;
            source.enabled = false;

            await CompleteAsync(source, playback);

            AssertResetSource(source);
            Assert.That(source.gameObject.activeSelf, Is.False);
        }

        [Test]
        public async Task Reuse_DisabledSource_IsEnabledForNextPlayback()
        {
            Initialize(0, 1);
            Task first = Play();
            AudioSource source = GetSfxSources()[0];
            source.enabled = false;
            _lifecycle.RaiseUpdated();
            await first;

            Task second = Play();
            Assert.That(GetSfxSources()[0], Is.SameAs(source));
            Assert.That(source.isActiveAndEnabled, Is.True);
            Assert.That(source.clip, Is.SameAs(_clip));
            await CompleteAsync(source, second);
        }

        [Test]
        public async Task Reuse_IgnoreListenerPause_DoesNotLeakIntoNextPlayback()
        {
            Initialize(0, 1);
            Task first = Play();
            AudioSource source = GetSfxSources()[0];
            source.ignoreListenerPause = true;
            await CompleteAsync(source, first);

            Task second = Play();
            Assert.That(GetSfxSources()[0], Is.SameAs(source));
            Assert.That(source.ignoreListenerPause, Is.False);
            source.Stop();
            _lifecycle.RaiseUpdated();
            Assert.That(second.IsCompleted, Is.False);
            await CompleteAsync(source, second);
        }

        private static void AssertResetSource(AudioSource source)
        {
            Assert.That(source.clip, Is.Null);
            Assert.That(source.loop, Is.False);
            Assert.That(source.volume, Is.EqualTo(1f));
            Assert.That(source.pitch, Is.EqualTo(1f));
            Assert.That(source.transform.localPosition, Is.EqualTo(Vector3.zero));
            Assert.That(source.playOnAwake, Is.False);
            Assert.That(source.spatialBlend, Is.Zero);
            Assert.That(source.ignoreListenerPause, Is.False);
            Assert.That(source.enabled, Is.True);
        }

        [Test]
        public async Task Burst_CreatesSourceWhenPoolIsEmpty()
        {
            Initialize(1, 2);
            Task first = Play();
            AudioSource firstSource = GetSfxSources()[0];
            Task second = Play();
            List<AudioSource> sources = GetSfxSources();
            Assert.That(sources.Count, Is.EqualTo(2));
            AudioSource secondSource = sources.Find(source => source != firstSource);
            await CompleteAsync(firstSource, first);
            await CompleteAsync(secondSource, second);
        }

        [TestCase(0)]
        [TestCase(1)]
        public async Task Return_RespectsRetainedCapacity(int capacity)
        {
            Initialize(0, capacity);
            Task first = Play();
            AudioSource firstSource = GetSfxSources()[0];
            Task second = Play();
            AudioSource secondSource = GetSfxSources().Find(source => source != firstSource);
            await CompleteAsync(firstSource, first);
            await CompleteAsync(secondSource, second);

            Assert.That(GetSfxSources().Count, Is.EqualTo(capacity));
            Assert.That(_host.DescribeSources(), Does.Contain($"retained idle {capacity}"));
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task Return_DestroyedIdleSource_DoesNotConsumeCapacity(bool componentOnly)
        {
            Initialize(2, 2);
            Task playback = Play();
            List<AudioSource> sources = GetSfxSources();
            AudioSource active = sources.Find(source => source.gameObject.activeSelf);
            AudioSource idle = sources.Find(source => !source.gameObject.activeSelf);
            GameObject idleObject = idle.gameObject;
            if (componentOnly)
            {
                UnityEngine.Object.DestroyImmediate(idle);
            }
            else
            {
                UnityEngine.Object.DestroyImmediate(idleObject);
            }

            await CompleteAsync(active, playback);
            Assert.That(idleObject == null, Is.True);
            Assert.That(active != null, Is.True);
            Assert.That(active.gameObject.activeSelf, Is.False);
            Assert.That(GetSfxSources().Count, Is.EqualTo(1));
        }

        [Test]
        public async Task Rent_DestroyedIdleComponent_CleansOrphanAndCreatesReplacement()
        {
            Initialize(1, 1);
            AudioSource idle = GetSfxSources()[0];
            GameObject orphan = idle.gameObject;
            UnityEngine.Object.DestroyImmediate(idle);

            Task playback = Play();
            Assert.That(orphan == null, Is.True);
            AudioSource replacement = GetSfxSources()[0];
            await CompleteAsync(replacement, playback);
        }

        [Test]
        public async Task Return_DestroyedActiveComponent_CleansOrphan()
        {
            Initialize(0, 1);
            Task playback = Play();
            AudioSource active = GetSfxSources()[0];
            GameObject orphan = active.gameObject;
            UnityEngine.Object.DestroyImmediate(active);
            _lifecycle.RaiseUpdated();
            await playback;

            Assert.That(orphan == null, Is.True);
            Assert.That(GetSfxSources().Count, Is.Zero);
        }

        [Test]
        public void Dispose_CleansAllIdleSourcesAndIsIdempotent()
        {
            Initialize(3, 3);
            AudioSource music = _host.MusicSource;
            DisposeScope();
            DisposeScope();

            Assert.That(_hostObject.transform.childCount, Is.Zero);
            Assert.That(music != null, Is.True);
        }

        private void Initialize(int prewarmed, int retained)
        {
            using (SerializedObject serialized = new SerializedObject(_host))
            {
                serialized.FindProperty("prewarmedSfxSources").intValue = prewarmed;
                serialized.FindProperty("retainedSfxSources").intValue = retained;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }

            ServiceCollection services = new ServiceCollection();
            services.AddSingleton<IMainThreadDispatcher>(new TestDispatcher());
            services.AddSingleton<IResourceService>(new TestResources(_clip));
            services.AddSingleton<IUnityLifecycle>(_lifecycle);
            services.AddAudioServices().AddUnityAudio(_host);
            _scope = services.BuildScope(new EmptyProvider());
            _audio = (IAudioService)_scope.GetService(typeof(IAudioService));
        }

        private Task Play()
        {
            Task playback = _audio.PlaySfxAsync(ClipKey);
            _playbacks.Add(playback);
            Assert.That(playback.IsCompleted, Is.False);
            return playback;
        }

        private async Task CompleteAsync(AudioSource source, Task playback)
        {
            source.clip = null;
            _lifecycle.RaiseUpdated();
            await playback;
        }

        private List<AudioSource> GetSfxSources()
        {
            List<AudioSource> sources = new List<AudioSource>(_hostObject.GetComponentsInChildren<AudioSource>(true));
            sources.Remove(_host.MusicSource);
            return sources;
        }

        private void DisposeScope()
        {
            IServiceScope scope = _scope;
            _scope = null;
            scope?.Dispose();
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

            public TestResources(AudioClip clip)
            {
                _clip = clip;
            }

            public Task<IResourceHandle<TResource>> LoadAsync<TResource>(string key, CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                return Task.FromResult((IResourceHandle<TResource>)(object)new TestHandle(key, _clip));
            }
        }

        private sealed class TestHandle : IResourceHandle<AudioClip>
        {
            public string Key { get; }
            public Type ResourceType => typeof(AudioClip);
            public AudioClip Value { get; }
            object IResourceHandle.Value => Value;
            public bool IsReleased { get; private set; }

            public TestHandle(string key, AudioClip clip)
            {
                Key = key;
                Value = clip;
            }

            public void Release() => IsReleased = true;
            public void Dispose() => Release();
        }

        private sealed class TestDispatcher : IMainThreadDispatcher
        {
            private readonly int _mainThreadId = Thread.CurrentThread.ManagedThreadId;
            public bool IsMainThread => Thread.CurrentThread.ManagedThreadId == _mainThreadId;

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
                cancellationToken.ThrowIfCancellationRequested();
                action();
                return Task.CompletedTask;
            }

            public Task<TResult> InvokeAsync<TResult>(Func<TResult> function, CancellationToken cancellationToken = default)
            {
                Assert.That(IsMainThread, Is.True);
                cancellationToken.ThrowIfCancellationRequested();
                return Task.FromResult(function());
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
