using System;
using System.Collections.Concurrent;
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
    public sealed class AudioSuspensionTests
    {
        private bool _originalPause;
        private GameObject _hostObject;
        private IServiceScope _scope;
        private IAudioSuspension _suspension;
        private TestDispatcher _dispatcher;

        [SetUp]
        public void SetUp()
        {
            _originalPause = AudioListener.pause;
            AudioListener.pause = false;
            _hostObject = new GameObject(nameof(AudioSuspensionTests));
            UnityAudioHost host = _hostObject.AddComponent<UnityAudioHost>();
            using (SerializedObject serialized = new SerializedObject(host))
            {
                serialized.FindProperty("prewarmedSfxSources").intValue = 0;
                serialized.FindProperty("retainedSfxSources").intValue = 0;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }

            _dispatcher = new TestDispatcher();
            ServiceCollection services = new ServiceCollection();
            services.AddSingleton<IMainThreadDispatcher>(_dispatcher);
            services.AddSingleton<IResourceService>(new UnexpectedResourceService());
            services.AddSingleton<IUnityLifecycle>(new TestLifecycle());
            services.AddUnityAudio(host);
            _scope = services.BuildScope(new EmptyProvider());
            _suspension = (IAudioSuspension)_scope.GetService(typeof(IAudioSuspension));
            Assert.That(_suspension, Is.Not.Null);
        }

        [TearDown]
        public void TearDown()
        {
            try
            {
                DisposeBackend();
            }
            finally
            {
                try
                {
                    if (_hostObject != null)
                    {
                        UnityEngine.Object.DestroyImmediate(_hostObject);
                    }
                }
                finally
                {
                    AudioListener.pause = _originalPause;
                }
            }
        }

        [Test]
        public void Acquire_FirstHandle_PausesAudio()
        {
            using (IDisposable handle = _suspension.AcquireSuspension())
            {
                Assert.That(_suspension.IsSuspended, Is.True);
                Assert.That(AudioListener.pause, Is.True);
            }
        }

        [Test]
        public void Release_WithRemainingHandles_KeepsAudioPaused()
        {
            using (IDisposable first = _suspension.AcquireSuspension())
            using (IDisposable second = _suspension.AcquireSuspension())
            {
                first.Dispose();
                Assert.That(_suspension.IsSuspended, Is.True);
                Assert.That(AudioListener.pause, Is.True);
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Release_LastHandle_RestoresAudio(bool previousPause)
        {
            AudioListener.pause = previousPause;
            _suspension.AcquireSuspension().Dispose();

            Assert.That(_suspension.IsSuspended, Is.False);
            Assert.That(AudioListener.pause, Is.EqualTo(previousPause));
        }

        [Test]
        public void DisposeHandle_MultipleTimes_ReleasesOnce()
        {
            using (IDisposable first = _suspension.AcquireSuspension())
            using (IDisposable second = _suspension.AcquireSuspension())
            {
                first.Dispose();
                first.Dispose();
                Assert.That(_suspension.IsSuspended, Is.True);
                Assert.That(AudioListener.pause, Is.True);
            }

            Assert.That(_suspension.IsSuspended, Is.False);
            Assert.That(AudioListener.pause, Is.False);
        }

        [Test]
        public void DisposeBackend_WithActiveHandles_EndsSuspension()
        {
            using (IDisposable handle = _suspension.AcquireSuspension())
            {
                DisposeBackend();
                Assert.That(_suspension.IsSuspended, Is.False);
                Assert.That(AudioListener.pause, Is.False);
            }
        }

        [Test]
        public void ReleaseHandle_AfterBackendDisposal_DoesNotMutateState()
        {
            IDisposable handle = _suspension.AcquireSuspension();
            DisposeBackend();
            AudioListener.pause = true;

            handle.Dispose();
            handle.Dispose();

            Assert.That(_suspension.IsSuspended, Is.False);
            Assert.That(AudioListener.pause, Is.True);
            Assert.That(_dispatcher.PendingCount, Is.Zero);
        }

        [Test]
        public void QueuedResume_AfterBackendDisposal_DoesNotResumeAudio()
        {
            IDisposable handle = _suspension.AcquireSuspension();
            ReleaseFromWorker(handle);
            Assert.That(_dispatcher.PendingCount, Is.EqualTo(1));
            Assert.That(AudioListener.pause, Is.True);

            DisposeBackend();
            Assert.That(AudioListener.pause, Is.False);
            AudioListener.pause = true;
            _dispatcher.Drain();

            Assert.That(AudioListener.pause, Is.True);
            Assert.That(_suspension.IsSuspended, Is.False);
        }

        [Test]
        public void QueuedResume_WhenReacquired_KeepsAudioPausedUntilLastRelease()
        {
            IDisposable first = _suspension.AcquireSuspension();
            ReleaseFromWorker(first);

            using (IDisposable second = _suspension.AcquireSuspension())
            {
                _dispatcher.Drain();
                Assert.That(AudioListener.pause, Is.True);
                Assert.That(_suspension.IsSuspended, Is.True);
            }

            Assert.That(AudioListener.pause, Is.False);
        }

        [Test]
        public void Acquire_AfterDisposal_Throws()
        {
            DisposeBackend();
            Assert.Throws<ObjectDisposedException>(() => _suspension.AcquireSuspension());
        }

        private static void ReleaseFromWorker(IDisposable handle)
        {
            Exception failure = null;
            Thread worker = new Thread(() =>
            {
                try
                {
                    handle.Dispose();
                }
                catch (Exception exception)
                {
                    failure = exception;
                }
            });
            worker.Start();
            worker.Join();
            Assert.That(failure, Is.Null);
        }

        private void DisposeBackend()
        {
            IServiceScope scope = _scope;
            _scope = null;
            scope?.Dispose();
        }

        private sealed class EmptyProvider : IServiceProvider
        {
            public object GetService(Type serviceType) => null;
        }

        private sealed class UnexpectedResourceService : IResourceService
        {
            public Task<bool> ExistsAsync<TResource>(string key, CancellationToken cancellationToken = default)
                => Task.FromResult(false);

            public Task<IResourceHandle<TResource>> LoadAsync<TResource>(string key, CancellationToken cancellationToken = default)
            {
                throw new InvalidOperationException("Suspension must not load audio resources.");
            }
        }

        private sealed class TestDispatcher : IMainThreadDispatcher
        {
            private readonly int _mainThreadId = Thread.CurrentThread.ManagedThreadId;
            private readonly ConcurrentQueue<Action> _pending = new ConcurrentQueue<Action>();

            public bool IsMainThread => Thread.CurrentThread.ManagedThreadId == _mainThreadId;
            public int PendingCount => _pending.Count;

            public bool TryPost(Action action)
            {
                _pending.Enqueue(action);
                return true;
            }

            public void Post(Action action) => TryPost(action);

            public Task InvokeAsync(Action action, CancellationToken cancellationToken = default)
            {
                throw new InvalidOperationException("Unexpected async dispatch in suspension test.");
            }

            public Task<TResult> InvokeAsync<TResult>(Func<TResult> function, CancellationToken cancellationToken = default)
            {
                throw new InvalidOperationException("Unexpected async dispatch in suspension test.");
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
            public bool HasFocus => true;
            public bool IsPaused => false;
            public bool IsQuitting => false;
            public event Action Updated { add { } remove { } }
            public event Action LateUpdated { add { } remove { } }
            public event Action FixedUpdated { add { } remove { } }
            public event Action<bool> FocusChanged { add { } remove { } }
            public event Action<bool> PauseChanged { add { } remove { } }
            public event Action LowMemory { add { } remove { } }
            public event Action Quitting { add { } remove { } }
        }
    }
}
