using System;
using System.Collections.Concurrent;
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
    public sealed class AudioBackendLifecycleTests
    {
        private const string MusicKey = "test/lifecycle-music";
        private const string SfxKey = "test/lifecycle-sfx";
        private const string PendingKey = "test/lifecycle-pending";
        private GameObject _hostObject;
        private AudioClip _clip;
        private AudioSource _musicSource;
        private UnityAudioHost _host;
        private IServiceScope _scope;
        private IAudioService _audio;
        private IAudioSfxBank _bank;
        private IAudioSuspension _suspension;
        private IDisposable _backend;
        private TestDispatcher _dispatcher;
        private TestLifecycle _lifecycle;
        private TestResources _resources;
        private bool _originalPause;
        private Task _pendingPreload;

        [SetUp]
        public void SetUp()
        {
            _scope = null;
            _backend = null;
            _pendingPreload = null;
            _originalPause = AudioListener.pause;
            AudioListener.pause = false;
            _hostObject = new GameObject(nameof(AudioBackendLifecycleTests));
            _host = _hostObject.AddComponent<UnityAudioHost>();
            using (SerializedObject serialized = new SerializedObject(_host))
            {
                serialized.FindProperty("prewarmedSfxSources").intValue = 0;
                serialized.FindProperty("retainedSfxSources").intValue = 0;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }

            _clip = AudioClip.Create("LifecycleTestClip", 441, 1, 44100, false);
            _dispatcher = new TestDispatcher();
            _lifecycle = new TestLifecycle();
            _resources = new TestResources(_clip);
            InitializeBackend();
        }

        private void InitializeBackend()
        {
            ServiceCollection services = new ServiceCollection();
            services.AddSingleton<IMainThreadDispatcher>(_dispatcher);
            services.AddSingleton<IUnityLifecycle>(_lifecycle);
            services.AddSingleton<IResourceService>(_resources);
            services.AddAudioServices().AddUnityAudio(_host);
            _scope = services.BuildScope(new EmptyProvider());
            _bank = (IAudioSfxBank)_scope.GetService(typeof(IAudioSfxBank));
            _backend = (IDisposable)_bank;
            _musicSource = _host.MusicSource;
            _audio = (IAudioService)_scope.GetService(typeof(IAudioService));
            _suspension = (IAudioSuspension)_scope.GetService(typeof(IAudioSuspension));
        }

        [TearDown]
        public async Task TearDown()
        {
            try
            {
                _dispatcher.RejectPosts = false;
                _lifecycle.RemoveFailure = null;
                _lifecycle.AddFailure = null;
                _resources.CancelPendingLoad();
                if (_pendingPreload != null)
                {
                    await ObserveFailureAsync(_pendingPreload);
                }

                try
                {
                    _backend?.Dispose();
                }
                finally
                {
                    _dispatcher.Drain();
                    _scope?.Dispose();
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
        public async Task Dispose_Repeatedly_ReleasesEachHandleOnce()
        {
            await PrepareOwnedResourcesAsync();
            _backend.Dispose();
            _backend.Dispose();

            AssertCleanupCompleted();
            Assert.That(_lifecycle.RemoveCount, Is.EqualTo(1));
        }

        [Test]
        public async Task Dispose_WithSuspension_StopsAudioBeforeRestoringPause()
        {
            await PrepareOwnedResourcesAsync();
            using (IDisposable suspension = _suspension.AcquireSuspension())
            {
                _backend.Dispose();
                AssertCleanupCompleted();
                Assert.That(_resources.Handles[0].PausedAtRelease, Is.True);
                Assert.That(_resources.Handles[1].PausedAtRelease, Is.True);
                Assert.That(AudioListener.pause, Is.False);
            }
        }

        [Test]
        public async Task Dispose_CancellationCallbackFailure_StillCleansResources()
        {
            await PrepareOwnedResourcesAsync();
            InvalidOperationException expected = new InvalidOperationException("Injected cancellation callback failure.");
            _resources.CancellationFailure = expected;
            _pendingPreload = _bank.PreloadSfxAsync(PendingKey);
            Assert.That(_pendingPreload.IsCompleted, Is.False);

            AggregateException failure = Assert.Throws<AggregateException>(() => _backend.Dispose());
            Assert.That(failure.Flatten().InnerExceptions, Does.Contain(expected));
            AssertCleanupCompleted();
            _resources.CancelPendingLoad();
            Assert.That(await ObserveFailureAsync(_pendingPreload), Is.InstanceOf<OperationCanceledException>());
        }

        [Test]
        public async Task Dispose_MusicReleaseFailure_StillCleansSfx()
        {
            await PrepareOwnedResourcesAsync();
            InvalidOperationException expected = new InvalidOperationException("Injected music release failure.");
            _resources.Handles[0].ReleaseFailure = expected;

            AggregateException failure = Assert.Throws<AggregateException>(() => _backend.Dispose());
            Assert.That(failure.Flatten().InnerExceptions, Does.Contain(expected));
            AssertCleanupCompleted();
        }

        [Test]
        public async Task Dispose_SfxReleaseFailure_StillRestoresListener()
        {
            await PrepareOwnedResourcesAsync();
            InvalidOperationException expected = new InvalidOperationException("Injected SFX release failure.");
            _resources.Handles[1].ReleaseFailure = expected;
            using (IDisposable suspension = _suspension.AcquireSuspension())
            {
                AggregateException failure = Assert.Throws<AggregateException>(() => _backend.Dispose());
                Assert.That(failure.Flatten().InnerExceptions, Does.Contain(expected));
                AssertCleanupCompleted();
                Assert.That(AudioListener.pause, Is.False);
            }
        }

        [Test]
        public async Task Dispose_UnsubscribeFailure_StillCleansResources()
        {
            await PrepareOwnedResourcesAsync();
            InvalidOperationException expected = new InvalidOperationException("Injected unsubscribe failure.");
            _lifecycle.RemoveFailure = expected;

            AggregateException failure = Assert.Throws<AggregateException>(() => _backend.Dispose());
            Assert.That(failure.Flatten().InnerExceptions, Does.Contain(expected));
            AssertCleanupCompleted();
        }

        [Test]
        public async Task Dispose_FromWorker_QueuesMainThreadCleanup()
        {
            await PrepareOwnedResourcesAsync();
            Assert.That(DisposeFromWorker(), Is.Null);
            Assert.That(_dispatcher.PendingCount, Is.EqualTo(1));
            Assert.That(_resources.Handles[0].ReleaseCount, Is.Zero);
            Assert.That(_resources.Handles[1].ReleaseCount, Is.Zero);

            _dispatcher.Drain();
            AssertCleanupCompleted();
            Assert.That(_resources.Handles[0].ReleaseThread, Is.EqualTo(Thread.CurrentThread.ManagedThreadId));
            Assert.That(_resources.Handles[1].ReleaseThread, Is.EqualTo(Thread.CurrentThread.ManagedThreadId));
        }

        [Test]
        public async Task Dispose_RejectedDispatch_CanRetryOnMainThread()
        {
            await PrepareOwnedResourcesAsync();
            _dispatcher.RejectPosts = true;
            Exception failure = DisposeFromWorker();
            Assert.That(failure, Is.InstanceOf<AggregateException>());
            Assert.That(_resources.Handles[0].ReleaseCount, Is.Zero);
            Assert.That(_dispatcher.PendingCount, Is.Zero);

            _backend.Dispose();
            AssertCleanupCompleted();
        }

        [Test]
        public async Task Dispose_QueuedCleanupAndMainThreadRetry_CleansOnce()
        {
            await PrepareOwnedResourcesAsync();
            Assert.That(DisposeFromWorker(), Is.Null);
            Assert.That(DisposeFromWorker(), Is.Null);
            Assert.That(_dispatcher.PendingCount, Is.EqualTo(1));

            _backend.Dispose();
            _dispatcher.Drain();
            AssertCleanupCompleted();
            Assert.That(_lifecycle.RemoveCount, Is.EqualTo(1));
        }

        [Test]
        public async Task Dispose_RejectsNewOperationsBeforeQueuedCleanup()
        {
            Assert.That(DisposeFromWorker(), Is.Null);
            Assert.Throws<ObjectDisposedException>(() => _bank.PreloadSfxAsync(SfxKey));
            Assert.That(await ObserveFailureAsync(_audio.PlayMusicAsync(MusicKey)), Is.InstanceOf<ObjectDisposedException>());
            Assert.That(await ObserveFailureAsync(_audio.PlaySfxAsync(SfxKey)), Is.InstanceOf<ObjectDisposedException>());
            Assert.That(await ObserveFailureAsync(_audio.StopMusicAsync()), Is.InstanceOf<ObjectDisposedException>());
            Assert.Throws<ObjectDisposedException>(() => _suspension.AcquireSuspension());
            Assert.That(_resources.Handles.Count, Is.Zero);
            _dispatcher.Drain();
        }

        [Test]
        public async Task Dispose_MultipleFailures_ReportsAllFailures()
        {
            await PrepareOwnedResourcesAsync();
            InvalidOperationException musicFailure = new InvalidOperationException("Injected music failure.");
            InvalidOperationException sfxFailure = new InvalidOperationException("Injected SFX failure.");
            InvalidOperationException unsubscribeFailure = new InvalidOperationException("Injected unsubscribe failure.");
            _resources.Handles[0].ReleaseFailure = musicFailure;
            _resources.Handles[1].ReleaseFailure = sfxFailure;
            _lifecycle.RemoveFailure = unsubscribeFailure;

            AggregateException failure = Assert.Throws<AggregateException>(() => _backend.Dispose());
            Assert.That(failure.Flatten().InnerExceptions, Does.Contain(musicFailure));
            Assert.That(failure.Flatten().InnerExceptions, Does.Contain(sfxFailure));
            Assert.That(failure.Flatten().InnerExceptions, Does.Contain(unsubscribeFailure));
            AssertCleanupCompleted();
        }

        [Test]
        public void Initialize_SubscribesLifecycleOnce()
        {
            Assert.That(_lifecycle.AddCount, Is.EqualTo(1));
            Assert.That(_lifecycle.SubscriberCount, Is.EqualTo(1));
        }

        [Test]
        public void Initialize_OffMainThread_RejectsBeforeSubscription()
        {
            ResetBackendForInitialization();
            ServiceCollection services = new ServiceCollection();
            services.AddSingleton<IMainThreadDispatcher>(_dispatcher);
            services.AddSingleton<IUnityLifecycle>(_lifecycle);
            services.AddSingleton<IResourceService>(_resources);
            services.AddAudioServices().AddUnityAudio(_host);
            _scope = services.BuildScope(new EmptyProvider());
            Exception failure = null;
            Thread worker = new Thread(() =>
            {
                try
                {
                    _scope.GetService(typeof(IAudioSfxBank));
                }
                catch (Exception exception)
                {
                    failure = exception;
                }
            });
            worker.Start();
            worker.Join();

            Assert.That(failure, Is.InstanceOf<InvalidOperationException>());
            Assert.That(_lifecycle.AddCount, Is.Zero);
        }

        [Test]
        public void Initialize_DestroyedMusicSource_RejectsBeforeSubscription()
        {
            ResetBackendForInitialization();
            UnityEngine.Object.DestroyImmediate(_musicSource);

            InvalidOperationException failure = Assert.Throws<InvalidOperationException>(() => InitializeBackend());
            Assert.That(failure.InnerException, Is.InstanceOf<InvalidOperationException>());
            Assert.That(_lifecycle.AddCount, Is.Zero);
        }

        [Test]
        public void Initialize_SfxCreationFailure_DetachesMusic()
        {
            ResetBackendForInitialization();
            _musicSource.clip = _clip;
            using (SerializedObject serialized = new SerializedObject(_host))
            {
                serialized.FindProperty("retainedSfxSources").intValue = -1;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }

            InvalidOperationException failure = Assert.Throws<InvalidOperationException>(() => InitializeBackend());
            Assert.That(failure.InnerException, Is.InstanceOf<ArgumentOutOfRangeException>());
            Assert.That(_musicSource.clip, Is.Null);
            Assert.That(_lifecycle.AddCount, Is.Zero);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Initialize_SubscriptionFailure_RollsBack(bool addBeforeFailure)
        {
            ResetBackendForInitialization();
            _musicSource.clip = _clip;
            InvalidOperationException expected = new InvalidOperationException("Injected subscription failure.");
            _lifecycle.AddFailure = expected;
            _lifecycle.AddBeforeFailure = addBeforeFailure;

            InvalidOperationException failure = Assert.Throws<InvalidOperationException>(() => InitializeBackend());
            Assert.That(failure.InnerException, Is.SameAs(expected));
            Assert.That(_musicSource.clip, Is.Null);
            Assert.That(_lifecycle.AddCount, Is.EqualTo(1));
            Assert.That(_lifecycle.RemoveCount, Is.EqualTo(1));
            Assert.That(_lifecycle.SubscriberCount, Is.Zero);
        }

        [Test]
        public void Initialize_RollbackFailure_PreservesBothExceptions()
        {
            ResetBackendForInitialization();
            _musicSource.clip = _clip;
            InvalidOperationException initializationFailure = new InvalidOperationException("Injected subscription failure.");
            InvalidOperationException rollbackFailure = new InvalidOperationException("Injected unsubscribe failure.");
            _lifecycle.AddFailure = initializationFailure;
            _lifecycle.AddBeforeFailure = true;
            _lifecycle.RemoveFailure = rollbackFailure;

            InvalidOperationException failure = Assert.Throws<InvalidOperationException>(() => InitializeBackend());
            Assert.That(failure.InnerException, Is.InstanceOf<AggregateException>());
            AggregateException rollback = (AggregateException)failure.InnerException;
            Assert.That(rollback.Flatten().InnerExceptions, Does.Contain(initializationFailure));
            Assert.That(rollback.Flatten().InnerExceptions, Does.Contain(rollbackFailure));
            Assert.That(_musicSource.clip, Is.Null);
            Assert.That(_lifecycle.SubscriberCount, Is.Zero);
        }

        [Test]
        public async Task Update_MusicCleanupFailure_StillCompletesSfx()
        {
            await _audio.PlayMusicAsync(MusicKey);
            Task playback = _audio.PlaySfxAsync(SfxKey);
            Assert.That(playback.IsCompleted, Is.False);
            AudioSource source = _hostObject.transform.GetChild(0).GetComponent<AudioSource>();
            source.Stop();
            UnityEngine.Object.DestroyImmediate(source.gameObject);
            UnityEngine.Object.DestroyImmediate(_musicSource);
            InvalidOperationException expected = new InvalidOperationException("Injected music release failure.");
            _resources.Handles[0].ReleaseFailure = expected;

            Assert.That(Assert.Throws<InvalidOperationException>(() => _lifecycle.RaiseUpdated()), Is.SameAs(expected));
            Assert.That(_resources.Handles[0].ReleaseCount, Is.EqualTo(1));
            Assert.That(_resources.Handles[1].ReleaseCount, Is.EqualTo(1));
            await playback;
        }

        [Test]
        public void RegisterAndBuildScope_DoNotInitializeHost()
        {
            ResetWithFreshHost();
            ServiceCollection services = CreateAudioRegistrations();
            Assert.That(_hostObject.GetComponents<AudioSource>().Length, Is.Zero);
            _scope = services.BuildScope(new EmptyProvider());
            Assert.That(_hostObject.GetComponents<AudioSource>().Length, Is.Zero);
            Assert.That(_lifecycle.AddCount, Is.Zero);

            _scope.Dispose();
            Assert.That(_hostObject.GetComponents<AudioSource>().Length, Is.Zero);
            Assert.That(_lifecycle.RemoveCount, Is.Zero);
        }

        [TestCase(typeof(IAudioBackend))]
        [TestCase(typeof(IAudioSfxBank))]
        [TestCase(typeof(IAudioSuspension))]
        [TestCase(typeof(IAudioService))]
        public void Resolve_FirstContract_UsesOneBackendAndScopeOwnsCleanup(Type contract)
        {
            ResetWithFreshHost();
            _scope = CreateAudioRegistrations().BuildScope(new EmptyProvider());

            Assert.That(_scope.GetService(contract), Is.Not.Null);
            IAudioBackend backend = _scope.GetRequiredService<IAudioBackend>();
            Assert.That(_scope.GetRequiredService<IAudioSfxBank>(), Is.SameAs(backend));
            Assert.That(_scope.GetRequiredService<IAudioSuspension>(), Is.SameAs(backend));
            Assert.That(_scope.GetRequiredService<IAudioBackend>(), Is.SameAs(backend));
            Assert.That(_scope.GetRequiredService<IAudioService>(), Is.SameAs(_scope.GetRequiredService<IAudioService>()));
            Assert.That(_lifecycle.AddCount, Is.EqualTo(1));
            Assert.That(_hostObject.GetComponents<AudioSource>().Length, Is.EqualTo(1));
            AudioSource source = _host.MusicSource;

            _scope.Dispose();
            _scope.Dispose();
            Assert.That(_lifecycle.RemoveCount, Is.EqualTo(1));
            Assert.That(_lifecycle.SubscriberCount, Is.Zero);
            Assert.That(_host != null, Is.True);
            Assert.That(_host.MusicSource, Is.SameAs(source));
        }

        [Test]
        public void Register_DuplicateHost_DoesNotInitializeEitherHost()
        {
            ResetWithFreshHost();
            ServiceCollection services = CreateAudioRegistrations();
            GameObject other = new GameObject("DuplicateAudioHost");
            try
            {
                UnityAudioHost host = other.AddComponent<UnityAudioHost>();
                Assert.Throws<InvalidOperationException>(() => services.AddUnityAudio(host));
                Assert.That(other.GetComponents<AudioSource>().Length, Is.Zero);
                Assert.That(_hostObject.GetComponents<AudioSource>().Length, Is.Zero);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(other);
            }
        }

        [Test]
        public void Register_BuiltCollection_DoesNotInitializeHost()
        {
            ResetWithFreshHost();
            ServiceCollection services = new ServiceCollection();
            _scope = services.BuildScope(new EmptyProvider());

            Assert.Throws<InvalidOperationException>(() => services.AddUnityAudio(_host));
            Assert.That(_hostObject.GetComponents<AudioSource>().Length, Is.Zero);
        }

        [Test]
        public void Resolve_MissingDependency_DoesNotInitializeHost()
        {
            ResetWithFreshHost();
            ServiceCollection services = CreateAudioRegistrations(false);
            _scope = services.BuildScope(new EmptyProvider());

            Assert.Throws<InvalidOperationException>(() => _scope.GetRequiredService<IAudioBackend>());
            Assert.That(_hostObject.GetComponents<AudioSource>().Length, Is.Zero);
            Assert.That(_lifecycle.AddCount, Is.Zero);
        }

        [Test]
        public void Resolve_FromWorker_DoesNotInitializeHostAndMainThreadCanRetry()
        {
            ResetWithFreshHost();
            _scope = CreateAudioRegistrations().BuildScope(new EmptyProvider());
            Exception failure = null;
            Thread worker = new Thread(() =>
            {
                try
                {
                    _scope.GetRequiredService<IAudioBackend>();
                }
                catch (Exception exception)
                {
                    failure = exception;
                }
            });
            worker.Start();
            worker.Join();

            Assert.That(failure, Is.InstanceOf<InvalidOperationException>());
            Assert.That(_hostObject.GetComponents<AudioSource>().Length, Is.Zero);
            Assert.That(_lifecycle.AddCount, Is.Zero);
            Assert.That(_scope.GetRequiredService<IAudioBackend>(), Is.Not.Null);
            Assert.That(_hostObject.GetComponents<AudioSource>().Length, Is.EqualTo(1));
            Assert.That(_lifecycle.AddCount, Is.EqualTo(1));
        }

        [Test]
        public void Resolve_InvalidConfiguration_DoesNotCreateSource()
        {
            ResetWithFreshHost();
            using (SerializedObject serialized = new SerializedObject(_host))
            {
                serialized.FindProperty("prewarmedSfxSources").intValue = 2;
                serialized.FindProperty("retainedSfxSources").intValue = 1;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }

            _scope = CreateAudioRegistrations().BuildScope(new EmptyProvider());
            Assert.That(_hostObject.GetComponents<AudioSource>().Length, Is.Zero);
            InvalidOperationException failure = Assert.Throws<InvalidOperationException>(() => _scope.GetRequiredService<IAudioBackend>());
            Assert.That(failure.InnerException, Is.InstanceOf<InvalidOperationException>());
            Assert.That(_hostObject.GetComponents<AudioSource>().Length, Is.Zero);
            Assert.That(_lifecycle.AddCount, Is.Zero);
        }

        [Test]
        public void Resolve_SubscriptionFailure_DoesNotPublishBackendAndRetryReusesHost()
        {
            ResetWithFreshHost();
            InvalidOperationException expected = new InvalidOperationException("Injected subscription failure.");
            _lifecycle.AddFailure = expected;
            _lifecycle.AddBeforeFailure = true;
            _scope = CreateAudioRegistrations().BuildScope(new EmptyProvider());

            InvalidOperationException failure = Assert.Throws<InvalidOperationException>(() => _scope.GetRequiredService<IAudioBackend>());
            Assert.That(failure.InnerException, Is.SameAs(expected));
            Assert.That(_lifecycle.SubscriberCount, Is.Zero);
            Assert.That(_lifecycle.RemoveCount, Is.EqualTo(1));
            AudioSource source = _host.MusicSource;

            _lifecycle.AddFailure = null;
            IAudioBackend backend = _scope.GetRequiredService<IAudioBackend>();
            Assert.That(_scope.GetRequiredService<IAudioSfxBank>(), Is.SameAs(backend));
            Assert.That(_host.MusicSource, Is.SameAs(source));
            Assert.That(_hostObject.GetComponents<AudioSource>().Length, Is.EqualTo(1));
            Assert.That(_lifecycle.AddCount, Is.EqualTo(2));
            Assert.That(_lifecycle.SubscriberCount, Is.EqualTo(1));
        }

        [TestCase(AudioChannel.Master)]
        [TestCase(AudioChannel.Music)]
        [TestCase(AudioChannel.Sfx)]
        public void Settings_DefaultsAndBoundaryValues_ArePreserved(AudioChannel channel)
        {
            Assert.That(_audio.GetVolume(channel), Is.EqualTo(1f));
            Assert.That(_audio.IsMuted(channel), Is.False);
            _audio.SetVolume(channel, 0f);
            Assert.That(_audio.GetVolume(channel), Is.Zero);
            _audio.SetVolume(channel, 1f);
            Assert.That(_audio.GetVolume(channel), Is.EqualTo(1f));
            _audio.SetMuted(channel, true);
            Assert.That(_audio.IsMuted(channel), Is.True);
            _audio.SetMuted(channel, false);
            Assert.That(_audio.IsMuted(channel), Is.False);
        }

        [TestCase(-0.1f)]
        [TestCase(1.1f)]
        [TestCase(float.NaN)]
        [TestCase(float.PositiveInfinity)]
        [TestCase(float.NegativeInfinity)]
        public void Settings_InvalidBackendVolume_DoesNotChangeState(float volume)
        {
            IAudioBackend backend = _scope.GetRequiredService<IAudioBackend>();
            ArgumentOutOfRangeException failure = Assert.Throws<ArgumentOutOfRangeException>(() => backend.SetVolume(AudioChannel.Master, volume));
            Assert.That(failure.ParamName, Is.EqualTo("volume"));
            Assert.That(backend.GetVolume(AudioChannel.Master), Is.EqualTo(1f));
            Assert.That(_dispatcher.PendingCount, Is.Zero);
        }

        [Test]
        public void Settings_InvalidBackendChannel_PreservesValidationOrder()
        {
            IAudioBackend backend = _scope.GetRequiredService<IAudioBackend>();
            AudioChannel invalid = (AudioChannel)(-1);
            Assert.That(Assert.Throws<ArgumentOutOfRangeException>(() => backend.SetVolume(invalid, float.NaN)).ParamName, Is.EqualTo("volume"));
            Assert.That(Assert.Throws<ArgumentOutOfRangeException>(() => backend.SetVolume(invalid, 1f)).ParamName, Is.EqualTo("channel"));
            Assert.That(Assert.Throws<ArgumentOutOfRangeException>(() => backend.GetVolume(invalid)).ParamName, Is.EqualTo("channel"));
            Assert.That(Assert.Throws<ArgumentOutOfRangeException>(() => backend.SetMuted(invalid, true)).ParamName, Is.EqualTo("channel"));
            Assert.That(Assert.Throws<ArgumentOutOfRangeException>(() => backend.IsMuted(invalid)).ParamName, Is.EqualTo("channel"));
        }

        [Test]
        public async Task Settings_MainThread_AppliesMasterChannelAndMuteToActivePlayers()
        {
            await _audio.PlayMusicAsync(MusicKey, new MusicPlayOptions(0.8f));
            Task playback = _audio.PlaySfxAsync(SfxKey, new SfxPlayOptions(0.6f));
            AudioSource sfx = _hostObject.transform.GetChild(0).GetComponent<AudioSource>();
            try
            {
                _audio.SetVolume(AudioChannel.Master, 0.5f);
                _audio.SetVolume(AudioChannel.Music, 0.25f);
                _audio.SetVolume(AudioChannel.Sfx, 0.5f);
                Assert.That(_musicSource.volume, Is.EqualTo(0.1f).Within(0.0001f));
                Assert.That(sfx.volume, Is.EqualTo(0.15f).Within(0.0001f));

                _audio.SetMuted(AudioChannel.Music, true);
                Assert.That(_musicSource.volume, Is.Zero);
                Assert.That(sfx.volume, Is.EqualTo(0.15f).Within(0.0001f));
                _audio.SetMuted(AudioChannel.Music, false);
                _audio.SetMuted(AudioChannel.Sfx, true);
                Assert.That(_musicSource.volume, Is.EqualTo(0.1f).Within(0.0001f));
                Assert.That(sfx.volume, Is.Zero);
                _audio.SetMuted(AudioChannel.Sfx, false);
                _audio.SetMuted(AudioChannel.Master, true);
                Assert.That(_musicSource.volume, Is.Zero);
                Assert.That(sfx.volume, Is.Zero);
                _audio.SetMuted(AudioChannel.Master, false);
                Assert.That(_musicSource.volume, Is.EqualTo(0.1f).Within(0.0001f));
                Assert.That(sfx.volume, Is.EqualTo(0.15f).Within(0.0001f));
                Assert.That(_dispatcher.PendingCount, Is.Zero);
            }
            finally
            {
                sfx.Stop();
                _lifecycle.RaiseUpdated();
                await playback;
            }
        }

        [Test]
        public async Task Settings_WorkerUpdates_CommitStateBeforeMainThreadApplication()
        {
            await _audio.PlayMusicAsync(MusicKey);
            Assert.That(RunOnWorker(() =>
            {
                _audio.SetVolume(AudioChannel.Master, 0.5f);
                _audio.SetVolume(AudioChannel.Music, 0.4f);
                _audio.SetMuted(AudioChannel.Music, true);
                Assert.That(_audio.GetVolume(AudioChannel.Master), Is.EqualTo(0.5f));
                Assert.That(_audio.GetVolume(AudioChannel.Music), Is.EqualTo(0.4f));
                Assert.That(_audio.IsMuted(AudioChannel.Music), Is.True);
            }), Is.Null);

            Assert.That(_musicSource.volume, Is.EqualTo(1f));
            Assert.That(_dispatcher.PendingCount, Is.EqualTo(3));
            _dispatcher.Drain();
            Assert.That(_musicSource.volume, Is.Zero);
            _audio.SetMuted(AudioChannel.Music, false);
            Assert.That(_musicSource.volume, Is.EqualTo(0.2f).Within(0.0001f));
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task Settings_RejectedVolumeDispatch_CanRetrySameValue(bool retryOnWorker)
        {
            await _audio.PlayMusicAsync(MusicKey);
            _dispatcher.RejectPosts = true;
            Assert.That(RunOnWorker(() => _audio.SetVolume(AudioChannel.Master, 0.4f)), Is.InstanceOf<InvalidOperationException>());
            Assert.That(_audio.GetVolume(AudioChannel.Master), Is.EqualTo(0.4f));
            Assert.That(_musicSource.volume, Is.EqualTo(1f));
            Assert.That(_dispatcher.PendingCount, Is.Zero);
            _dispatcher.RejectPosts = false;
            if (retryOnWorker)
            {
                Assert.That(RunOnWorker(() => _audio.SetVolume(AudioChannel.Master, 0.4f)), Is.Null);
                Assert.That(_dispatcher.PendingCount, Is.EqualTo(1));
                _dispatcher.Drain();
            }
            else
            {
                _audio.SetVolume(AudioChannel.Master, 0.4f);
            }

            Assert.That(_musicSource.volume, Is.EqualTo(0.4f).Within(0.0001f));
            Assert.That(RunOnWorker(() => _audio.SetVolume(AudioChannel.Master, 0.4f)), Is.Null);
            Assert.That(_dispatcher.PendingCount, Is.Zero);
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task Settings_RejectedMuteDispatch_CanRetrySameValue(bool retryOnWorker)
        {
            await _audio.PlayMusicAsync(MusicKey);
            _dispatcher.RejectPosts = true;
            Assert.That(RunOnWorker(() => _audio.SetMuted(AudioChannel.Music, true)), Is.InstanceOf<InvalidOperationException>());
            Assert.That(_audio.IsMuted(AudioChannel.Music), Is.True);
            Assert.That(_musicSource.volume, Is.EqualTo(1f));
            _dispatcher.RejectPosts = false;
            if (retryOnWorker)
            {
                Assert.That(RunOnWorker(() => _audio.SetMuted(AudioChannel.Music, true)), Is.Null);
                _dispatcher.Drain();
            }
            else
            {
                _audio.SetMuted(AudioChannel.Music, true);
            }

            Assert.That(_musicSource.volume, Is.Zero);
            Assert.That(RunOnWorker(() => _audio.SetMuted(AudioChannel.Music, true)), Is.Null);
            Assert.That(_dispatcher.PendingCount, Is.Zero);
        }

        [Test]
        public async Task Settings_QueuedCallbacks_DoNotOverwriteNewerMainThreadApplication()
        {
            await _audio.PlayMusicAsync(MusicKey);
            Assert.That(RunOnWorker(() =>
            {
                _audio.SetVolume(AudioChannel.Master, 0.2f);
                _audio.SetVolume(AudioChannel.Master, 0.3f);
            }), Is.Null);
            _audio.SetVolume(AudioChannel.Master, 0.7f);
            Assert.That(_musicSource.volume, Is.EqualTo(0.7f).Within(0.0001f));

            // A sentinel verifies that redundant callbacks do not touch the source.
            _musicSource.volume = 0.9f;
            _dispatcher.Drain();
            Assert.That(_musicSource.volume, Is.EqualTo(0.9f).Within(0.0001f));
            _audio.SetVolume(AudioChannel.Master, 0.6f);
            Assert.That(_musicSource.volume, Is.EqualTo(0.6f).Within(0.0001f));
        }

        [Test]
        public async Task Settings_ConcurrentWorkers_RetainIndependentChannelChanges()
        {
            await _audio.PlayMusicAsync(MusicKey);
            Exception firstFailure = null;
            Exception secondFailure = null;
            Thread first = new Thread(() =>
            {
                try
                {
                    _audio.SetVolume(AudioChannel.Master, 0.5f);
                    _audio.SetMuted(AudioChannel.Sfx, true);
                }
                catch (Exception exception)
                {
                    firstFailure = exception;
                }
            });
            Thread second = new Thread(() =>
            {
                try
                {
                    _audio.SetVolume(AudioChannel.Music, 0.4f);
                    _audio.SetVolume(AudioChannel.Sfx, 0.3f);
                }
                catch (Exception exception)
                {
                    secondFailure = exception;
                }
            });
            first.Start();
            second.Start();
            first.Join();
            second.Join();

            Assert.That(firstFailure, Is.Null);
            Assert.That(secondFailure, Is.Null);
            Assert.That(_audio.GetVolume(AudioChannel.Master), Is.EqualTo(0.5f));
            Assert.That(_audio.GetVolume(AudioChannel.Music), Is.EqualTo(0.4f));
            Assert.That(_audio.GetVolume(AudioChannel.Sfx), Is.EqualTo(0.3f));
            Assert.That(_audio.IsMuted(AudioChannel.Sfx), Is.True);
            _dispatcher.Drain();
            Assert.That(_musicSource.volume, Is.EqualTo(0.2f).Within(0.0001f));
        }

        [Test]
        public async Task Settings_LateCallbackAfterShutdown_DoesNotApplyPendingVolume()
        {
            await _audio.PlayMusicAsync(MusicKey);
            Assert.That(RunOnWorker(() => _audio.SetVolume(AudioChannel.Master, 0.4f)), Is.Null);
            Assert.That(DisposeFromWorker(), Is.Null);
            Assert.That(_dispatcher.PendingCount, Is.EqualTo(2));
            Assert.Throws<ObjectDisposedException>(() => _audio.GetVolume(AudioChannel.Master));
            Assert.Throws<ObjectDisposedException>(() => _audio.IsMuted(AudioChannel.Master));
            Assert.Throws<ObjectDisposedException>(() => _audio.SetVolume(AudioChannel.Master, 0.4f));
            Assert.Throws<ObjectDisposedException>(() => _audio.SetMuted(AudioChannel.Master, true));
            _dispatcher.Drain();
            Assert.That(_musicSource.clip, Is.Null);
            Assert.That(_musicSource.volume, Is.EqualTo(1f));
            Assert.That(_lifecycle.RemoveCount, Is.EqualTo(1));
        }

        private ServiceCollection CreateAudioRegistrations(bool includeResources = true)
        {
            ServiceCollection services = new ServiceCollection();
            services.AddSingleton<IMainThreadDispatcher>(_dispatcher);
            services.AddSingleton<IUnityLifecycle>(_lifecycle);
            if (includeResources)
            {
                services.AddSingleton<IResourceService>(_resources);
            }

            return services.AddAudioServices().AddUnityAudio(_host);
        }

        private void ResetWithFreshHost()
        {
            ResetBackendForInitialization();
            UnityEngine.Object.DestroyImmediate(_hostObject);
            _hostObject = new GameObject(nameof(AudioBackendLifecycleTests));
            _host = _hostObject.AddComponent<UnityAudioHost>();
            using (SerializedObject serialized = new SerializedObject(_host))
            {
                serialized.FindProperty("prewarmedSfxSources").intValue = 0;
                serialized.FindProperty("retainedSfxSources").intValue = 0;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private void ResetBackendForInitialization()
        {
            _backend.Dispose();
            _scope.Dispose();
            _backend = null;
            _scope = null;
            _lifecycle = new TestLifecycle();
        }

        private async Task PrepareOwnedResourcesAsync()
        {
            await _audio.PlayMusicAsync(MusicKey);
            await _bank.PreloadSfxAsync(SfxKey);
            Assert.That(_resources.Handles.Count, Is.EqualTo(2));
        }

        private void AssertCleanupCompleted()
        {
            Assert.That(_musicSource.clip, Is.Null);
            Assert.That(_resources.Handles[0].ReleaseCount, Is.EqualTo(1));
            Assert.That(_resources.Handles[1].ReleaseCount, Is.EqualTo(1));
        }

        private Exception DisposeFromWorker() => RunOnWorker(_backend.Dispose);

        private static Exception RunOnWorker(Action action)
        {
            Exception failure = null;
            Thread worker = new Thread(() =>
            {
                try
                {
                    action();
                }
                catch (Exception exception)
                {
                    failure = exception;
                }
            });
            worker.Start();
            worker.Join();
            return failure;
        }

        private static async Task<Exception> ObserveFailureAsync(Task operation)
        {
            try
            {
                await operation;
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
            private TaskCompletionSource<bool> _pendingLoad;
            public List<TestHandle> Handles { get; } = new List<TestHandle>();
            public Exception CancellationFailure { get; set; }

            public TestResources(AudioClip clip)
            {
                _clip = clip;
            }

            public async Task<IResourceHandle<TResource>> LoadAsync<TResource>(string key, CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (key == PendingKey)
                {
                    Exception failure = CancellationFailure;
                    _pendingLoad = new TaskCompletionSource<bool>();
                    using (cancellationToken.Register(() =>
                    {
                        if (failure != null)
                        {
                            throw failure;
                        }
                    }))
                    {
                        await _pendingLoad.Task;
                    }
                }

                TestHandle handle = new TestHandle(key, _clip);
                Handles.Add(handle);
                return (IResourceHandle<TResource>)(object)handle;
            }

            public void CancelPendingLoad() => _pendingLoad?.TrySetCanceled();
        }

        private sealed class TestHandle : IResourceHandle<AudioClip>
        {
            public string Key { get; }
            public Type ResourceType => typeof(AudioClip);
            public AudioClip Value { get; }
            object IResourceHandle.Value => Value;
            public bool IsReleased => ReleaseCount != 0;
            public int ReleaseCount { get; private set; }
            public int ReleaseThread { get; private set; }
            public bool PausedAtRelease { get; private set; }
            public Exception ReleaseFailure { get; set; }

            public TestHandle(string key, AudioClip clip)
            {
                Key = key;
                Value = clip;
            }

            public void Release()
            {
                ReleaseCount++;
                ReleaseThread = Thread.CurrentThread.ManagedThreadId;
                PausedAtRelease = AudioListener.pause;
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
            private readonly ConcurrentQueue<Action> _pending = new ConcurrentQueue<Action>();
            public bool IsMainThread => Thread.CurrentThread.ManagedThreadId == _mainThreadId;
            public int PendingCount => _pending.Count;
            public bool RejectPosts { get; set; }

            public bool TryPost(Action action)
            {
                if (RejectPosts)
                {
                    return false;
                }

                _pending.Enqueue(action);
                return true;
            }

            public void Post(Action action)
            {
                if (!TryPost(action))
                {
                    throw new InvalidOperationException("Injected dispatch rejection.");
                }
            }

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

            public void Drain()
            {
                Assert.That(IsMainThread, Is.True);
                while (_pending.TryDequeue(out Action action))
                {
                    action();
                }
            }
        }

        private sealed class TestLifecycle : IUnityLifecycle
        {
            private Action _updated;
            public bool HasFocus => true;
            public bool IsPaused => false;
            public bool IsQuitting => false;
            public int AddCount { get; private set; }
            public int RemoveCount { get; private set; }
            public int SubscriberCount => _updated?.GetInvocationList().Length ?? 0;
            public Exception AddFailure { get; set; }
            public Exception RemoveFailure { get; set; }
            public bool AddBeforeFailure { get; set; }

            public void RaiseUpdated() => _updated?.Invoke();

            public event Action Updated
            {
                add
                {
                    AddCount++;
                    if (AddFailure == null || AddBeforeFailure)
                    {
                        _updated += value;
                    }

                    if (AddFailure != null)
                    {
                        throw AddFailure;
                    }
                }
                remove
                {
                    RemoveCount++;
                    _updated -= value;
                    if (RemoveFailure != null)
                    {
                        throw RemoveFailure;
                    }
                }
            }

            public event Action LateUpdated { add { } remove { } }
            public event Action FixedUpdated { add { } remove { } }
            public event Action<bool> FocusChanged { add { } remove { } }
            public event Action<bool> PauseChanged { add { } remove { } }
            public event Action LowMemory { add { } remove { } }
            public event Action Quitting { add { } remove { } }
        }
    }
}
