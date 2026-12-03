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
    public sealed class AudioSfxBankTests
    {
        private const string ClipKey = "test/sfx";
        private GameObject _hostObject;
        private AudioClip _clip;
        private IServiceScope _scope;
        private IAudioService _audio;
        private IAudioSfxBank _bank;
        private TestResources _resources;
        private ControlledDispatcher _dispatcher;
        private readonly List<Task> _playbacks = new List<Task>();
        private readonly List<CancellationTokenSource> _tokens = new List<CancellationTokenSource>();

        [SetUp]
        public void SetUp()
        {
            _scope = null;
            _hostObject = new GameObject(nameof(AudioSfxBankTests));
            UnityAudioHost host = _hostObject.AddComponent<UnityAudioHost>();
            using (SerializedObject serialized = new SerializedObject(host))
            {
                serialized.FindProperty("prewarmedSfxSources").intValue = 0;
                serialized.FindProperty("retainedSfxSources").intValue = 0;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }

            _clip = AudioClip.Create("SfxBankTestClip", 441, 1, 44100, false);
            _dispatcher = new ControlledDispatcher();
            _resources = new TestResources(_clip);
            ServiceCollection services = new ServiceCollection();
            services.AddSingleton<IMainThreadDispatcher>(_dispatcher);
            services.AddSingleton<IResourceService>(_resources);
            services.AddSingleton<IUnityLifecycle>(new TestLifecycle());
            services.AddAudioServices().AddUnityAudio(host);
            _scope = services.BuildScope(new EmptyProvider());
            _bank = (IAudioSfxBank)_scope.GetService(typeof(IAudioSfxBank));
            _audio = (IAudioService)_scope.GetService(typeof(IAudioService));
            Assert.That(_bank, Is.Not.Null);
            Assert.That(_audio, Is.Not.Null);
        }

        [TearDown]
        public async Task TearDown()
        {
            try
            {
                foreach (CancellationTokenSource token in _tokens)
                {
                    token.Cancel();
                }

                _resources?.CompletePendingLoads();
                _dispatcher?.RejectAllCommits();
                foreach (Task playback in _playbacks)
                {
                    try
                    {
                        await playback;
                    }
                    catch (Exception)
                    {
                        // Individual tests assert operation failures.
                    }
                }
            }
            finally
            {
                try
                {
                    DisposeBank();
                }
                finally
                {
                    foreach (CancellationTokenSource token in _tokens)
                    {
                        token.Dispose();
                    }

                    _tokens.Clear();
                    _playbacks.Clear();
                    if (_hostObject != null)
                    {
                        UnityEngine.Object.DestroyImmediate(_hostObject);
                    }

                    if (_clip != null)
                    {
                        UnityEngine.Object.DestroyImmediate(_clip);
                    }
                }
            }
        }

        [Test]
        public async Task Preload_AlreadyResident_DoesNotLoadAgain()
        {
            await _bank.PreloadSfxAsync(ClipKey);
            await _bank.PreloadSfxAsync(ClipKey);
            Assert.That(_resources.Handles.Count, Is.EqualTo(1));
            Assert.That(_resources.Handles[0].ReleaseCount, Is.Zero);
        }

        [Test]
        public async Task Release_NoBorrowers_ReleasesResourceOnce()
        {
            TestHandle resident = await PreloadAsync();
            _bank.ReleasePreloadedSfx(ClipKey);
            Assert.That(resident.ReleaseCount, Is.EqualTo(1));
        }

        [Test]
        public async Task Release_WithPendingBorrow_KeepsResourceUntilCleanup()
        {
            TestHandle resident = await PreloadAsync();
            Task playback = Borrow(out CancellationTokenSource token);
            _bank.ReleasePreloadedSfx(ClipKey);
            Assert.That(resident.ReleaseCount, Is.Zero);
            Assert.That(_resources.Handles.Count, Is.EqualTo(1));
            await CancelAsync(playback, token);
            Assert.That(resident.ReleaseCount, Is.EqualTo(1));
        }

        [Test]
        public async Task Release_WithMultipleBorrows_WaitsForLastLease()
        {
            TestHandle resident = await PreloadAsync();
            Task first = Borrow(out CancellationTokenSource firstToken);
            Task second = Borrow(out CancellationTokenSource secondToken);
            _bank.ReleasePreloadedSfx(ClipKey);
            await CancelAsync(first, firstToken);
            Assert.That(resident.ReleaseCount, Is.Zero);
            await CancelAsync(second, secondToken);
            Assert.That(resident.ReleaseCount, Is.EqualTo(1));
        }

        [Test]
        public async Task Cancel_BeforeCommit_ReleasesLeaseButKeepsBankOwnership()
        {
            TestHandle resident = await PreloadAsync();
            Task playback = Borrow(out CancellationTokenSource token);
            await CancelAsync(playback, token);
            Assert.That(resident.ReleaseCount, Is.Zero);
            _bank.ReleasePreloadedSfx(ClipKey);
            Assert.That(resident.ReleaseCount, Is.EqualTo(1));
        }

        [Test]
        public async Task Preload_AfterRelease_CreatesIndependentEntry()
        {
            TestHandle oldResident = await PreloadAsync();
            Task oldPlayback = Borrow(out CancellationTokenSource oldToken);
            _bank.ReleasePreloadedSfx(ClipKey);
            TestHandle newResident = await PreloadAsync();
            Task newPlayback = Borrow(out CancellationTokenSource newToken);
            Assert.That(newResident, Is.Not.SameAs(oldResident));
            Assert.That(_resources.Handles.Count, Is.EqualTo(2));
            await CancelAsync(oldPlayback, oldToken);
            Assert.That(oldResident.ReleaseCount, Is.EqualTo(1));
            Assert.That(newResident.ReleaseCount, Is.Zero);
            await CancelAsync(newPlayback, newToken);
            Assert.That(newResident.ReleaseCount, Is.Zero);
            _bank.ReleasePreloadedSfx(ClipKey);
            Assert.That(newResident.ReleaseCount, Is.EqualTo(1));
        }

        [Test]
        public async Task Release_Repeatedly_DoesNotDoubleRelease()
        {
            TestHandle resident = await PreloadAsync();
            _bank.ReleasePreloadedSfx(ClipKey);
            _bank.ReleasePreloadedSfx(ClipKey);
            DisposeBank();
            Assert.That(resident.ReleaseCount, Is.EqualTo(1));
        }

        [Test]
        public async Task Dispose_WithPendingBorrow_DropsBankOwnershipWithoutEarlyRelease()
        {
            TestHandle resident = await PreloadAsync();
            Task playback = Borrow(out _);
            DisposeBank();
            Assert.That(resident.ReleaseCount, Is.Zero);
            _dispatcher.RejectNextCommit();
            await AssertCanceledAsync(playback);
            Assert.That(resident.ReleaseCount, Is.EqualTo(1));
        }

        [Test]
        public async Task Preload_AlreadyCanceled_DoesNotLoad()
        {
            CancellationTokenSource token = CreateToken();
            token.Cancel();
            await AssertCanceledAsync(_bank.PreloadSfxAsync(ClipKey, token.Token));
            Assert.That(_resources.Handles.Count, Is.Zero);
        }

        [Test]
        public async Task Preload_CallerCancelsDuringLoad_PropagatesCancellation()
        {
            CancellationTokenSource token = CreateToken();
            _resources.HoldNextLoad = true;
            Task preload = TrackPreload(token.Token);
            Assert.That(preload.IsCompleted, Is.False);
            token.Cancel();
            Assert.That(_resources.PendingToken.IsCancellationRequested, Is.True);
            _resources.CompletePendingLoads();

            await AssertCanceledAsync(preload);
            Assert.That(_resources.Handles.Count, Is.Zero);
        }

        [Test]
        public async Task Preload_DisposeDuringLoad_CancelsLoader()
        {
            _resources.HoldNextLoad = true;
            Task preload = TrackPreload(CreateToken().Token);
            Assert.That(preload.IsCompleted, Is.False);
            DisposeBank();
            Assert.That(_resources.PendingToken.IsCancellationRequested, Is.True);
            _resources.CompletePendingLoads();

            await AssertCanceledAsync(preload);
            Assert.That(_resources.Handles.Count, Is.Zero);
        }

        [Test]
        public async Task Preload_LoaderReturnsAfterCancellation_ReleasesPendingHandle()
        {
            CancellationTokenSource token = CreateToken();
            _resources.HoldNextLoad = true;
            _resources.IgnorePendingCancellation = true;
            Task preload = TrackPreload(token.Token);
            token.Cancel();
            _resources.CompletePendingLoads();

            await AssertCanceledAsync(preload);
            Assert.That(_resources.Handles[0].ReleaseCount, Is.EqualTo(1));
        }

        [Test]
        public async Task Preload_DisposeBeforeCommit_ReleasesPendingHandle()
        {
            _dispatcher.HoldNextCommit = true;
            Task preload = TrackPreload(CreateToken().Token);
            Assert.That(_dispatcher.PendingCount, Is.EqualTo(1));
            DisposeBank();
            _dispatcher.RejectNextCommit();

            await AssertCanceledAsync(preload);
            Assert.That(_resources.Handles[0].ReleaseCount, Is.EqualTo(1));
        }

        [Test]
        public async Task Preload_ConcurrentSameKey_ReleasesOnlyDuplicate()
        {
            _dispatcher.HoldNextCommit = true;
            Task first = TrackPreload(CreateToken().Token);
            Task second = TrackPreload(CreateToken().Token);
            await second;
            _dispatcher.ExecuteNextCommit();
            await first;

            Assert.That(_resources.Handles.Count, Is.EqualTo(2));
            Assert.That(_resources.Handles[0].ReleaseCount, Is.EqualTo(1));
            Assert.That(_resources.Handles[1].ReleaseCount, Is.Zero);
            _bank.ReleasePreloadedSfx(ClipKey);
            Assert.That(_resources.Handles[1].ReleaseCount, Is.EqualTo(1));
        }

        [Test]
        public async Task Preload_CommitFailure_ReleasesPendingHandle()
        {
            InvalidOperationException expected = new InvalidOperationException("Injected preload commit failure.");
            _dispatcher.NextCommitFailure = expected;
            Task preload = TrackPreload(CreateToken().Token);

            Assert.That(await ObserveFailureAsync(preload), Is.SameAs(expected));
            Assert.That(_resources.Handles[0].ReleaseCount, Is.EqualTo(1));
        }

        [Test]
        public async Task Preload_CommitAndReleaseFailure_PreservesBothExceptions()
        {
            InvalidOperationException commitFailure = new InvalidOperationException("Injected commit failure.");
            InvalidOperationException releaseFailure = new InvalidOperationException("Injected release failure.");
            _dispatcher.NextCommitFailure = commitFailure;
            _resources.NextReleaseFailure = releaseFailure;
            Task preload = TrackPreload(CreateToken().Token);

            Exception failure = await ObserveFailureAsync(preload);
            Assert.That(failure, Is.InstanceOf<AggregateException>());
            AggregateException aggregate = (AggregateException)failure;
            Assert.That(aggregate.InnerExceptions[0], Is.SameAs(commitFailure));
            Assert.That(aggregate.InnerExceptions[1], Is.SameAs(releaseFailure));
            Assert.That(_resources.Handles[0].ReleaseCount, Is.EqualTo(1));
        }

        [Test]
        public async Task Preload_CancelAfterCommit_RetainsBankOwnership()
        {
            CancellationTokenSource token = CreateToken();
            _dispatcher.AfterNextCommit = token.Cancel;
            await TrackPreload(token.Token);

            Assert.That(token.IsCancellationRequested, Is.True);
            Assert.That(_resources.Handles[0].ReleaseCount, Is.Zero);
            await _bank.PreloadSfxAsync(ClipKey);
            Assert.That(_resources.Handles.Count, Is.EqualTo(1));
            _bank.ReleasePreloadedSfx(ClipKey);
            Assert.That(_resources.Handles[0].ReleaseCount, Is.EqualTo(1));
        }

        private CancellationTokenSource CreateToken()
        {
            CancellationTokenSource token = new CancellationTokenSource();
            _tokens.Add(token);
            return token;
        }

        private Task TrackPreload(CancellationToken token)
        {
            Task preload = _bank.PreloadSfxAsync(ClipKey, token);
            _playbacks.Add(preload);
            return preload;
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

        private async Task<TestHandle> PreloadAsync()
        {
            await _bank.PreloadSfxAsync(ClipKey);
            return _resources.Handles[_resources.Handles.Count - 1];
        }

        private Task Borrow(out CancellationTokenSource token)
        {
            token = new CancellationTokenSource();
            _tokens.Add(token);
            _dispatcher.HoldNextCommit = true;
            Task playback = _audio.PlaySfxAsync(ClipKey, cancellationToken: token.Token);
            _playbacks.Add(playback);
            Assert.That(_dispatcher.PendingCount, Is.GreaterThan(0));
            Assert.That(playback.IsCompleted, Is.False);
            return playback;
        }

        private async Task CancelAsync(Task playback, CancellationTokenSource token)
        {
            token.Cancel();
            _dispatcher.RejectNextCommit();
            await AssertCanceledAsync(playback);
        }

        private static async Task AssertCanceledAsync(Task playback)
        {
            try
            {
                await playback;
                Assert.Fail("Playback should have been canceled before commit.");
            }
            catch (OperationCanceledException)
            {
                Assert.That(playback.IsCanceled, Is.True);
            }
        }

        private void DisposeBank()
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
            private Action _completePendingLoad;
            public List<TestHandle> Handles { get; } = new List<TestHandle>();
            public bool HoldNextLoad { get; set; }
            public bool IgnorePendingCancellation { get; set; }
            public CancellationToken PendingToken { get; private set; }
            public Exception NextReleaseFailure { get; set; }

            public TestResources(AudioClip clip)
            {
                _clip = clip;
            }

            public Task<IResourceHandle<TResource>> LoadAsync<TResource>(string key, CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (!HoldNextLoad)
                {
                    return Task.FromResult(CreateHandle<TResource>(key));
                }

                HoldNextLoad = false;
                PendingToken = cancellationToken;
                TaskCompletionSource<IResourceHandle<TResource>> completion = new TaskCompletionSource<IResourceHandle<TResource>>();
                _completePendingLoad = () =>
                {
                    if (cancellationToken.IsCancellationRequested && !IgnorePendingCancellation)
                    {
                        completion.SetCanceled();
                    }
                    else
                    {
                        completion.SetResult(CreateHandle<TResource>(key));
                    }
                };
                return completion.Task;
            }

            public void CompletePendingLoads()
            {
                Action complete = _completePendingLoad;
                _completePendingLoad = null;
                complete?.Invoke();
            }

            private IResourceHandle<TResource> CreateHandle<TResource>(string key)
            {
                TestHandle handle = new TestHandle(key, _clip) { ReleaseFailure = NextReleaseFailure };
                NextReleaseFailure = null;
                Handles.Add(handle);
                return (IResourceHandle<TResource>)(object)handle;
            }
        }

        private sealed class TestHandle : IResourceHandle<AudioClip>
        {
            private readonly AudioClip _clip;
            public string Key { get; }
            public Type ResourceType => typeof(AudioClip);
            public int ReleaseCount { get; private set; }
            public Exception ReleaseFailure { get; set; }
            public bool IsReleased => ReleaseCount != 0;
            public AudioClip Value => !IsReleased ? _clip : throw new ObjectDisposedException(nameof(TestHandle));
            object IResourceHandle.Value => Value;

            public TestHandle(string key, AudioClip clip)
            {
                Key = key;
                _clip = clip;
            }

            public void Release()
            {
                ReleaseCount++;
                if (ReleaseFailure != null)
                {
                    throw ReleaseFailure;
                }
            }
            public void Dispose() => Release();
        }

        // Holds only explicitly selected commits; other invocations run immediately.
        private sealed class ControlledDispatcher : IMainThreadDispatcher
        {
            private readonly int _mainThreadId = Thread.CurrentThread.ManagedThreadId;
            private readonly Queue<PendingCommit> _commits = new Queue<PendingCommit>();
            public bool IsMainThread => Thread.CurrentThread.ManagedThreadId == _mainThreadId;
            public int PendingCount => _commits.Count;
            public bool HoldNextCommit { get; set; }
            public Exception NextCommitFailure { get; set; }
            public Action AfterNextCommit { get; set; }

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
                if (cancellationToken.CanBeCanceled && HoldNextCommit)
                {
                    HoldNextCommit = false;
                    PendingCommit commit = new PendingCommit(action, cancellationToken);
                    _commits.Enqueue(commit);
                    return commit.Completion.Task;
                }

                try
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    if (cancellationToken.CanBeCanceled && NextCommitFailure != null)
                    {
                        Exception failure = NextCommitFailure;
                        NextCommitFailure = null;
                        throw failure;
                    }

                    action();
                    if (cancellationToken.CanBeCanceled)
                    {
                        Action afterCommit = AfterNextCommit;
                        AfterNextCommit = null;
                        afterCommit?.Invoke();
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
                cancellationToken.ThrowIfCancellationRequested();
                return Task.FromResult(function());
            }

            public void ExecuteNextCommit()
            {
                PendingCommit commit = _commits.Dequeue();
                try
                {
                    commit.Token.ThrowIfCancellationRequested();
                    commit.Action();
                    commit.Completion.SetResult(true);
                }
                catch (OperationCanceledException) when (commit.Token.IsCancellationRequested)
                {
                    commit.Completion.SetCanceled();
                }
                catch (Exception exception)
                {
                    commit.Completion.SetException(exception);
                }
            }

            public void RejectNextCommit()
            {
                PendingCommit commit = _commits.Dequeue();
                Assert.That(commit.Token.IsCancellationRequested, Is.True);
                commit.Completion.SetCanceled();
            }

            public void RejectAllCommits()
            {
                while (_commits.Count != 0)
                {
                    RejectNextCommit();
                }
            }

            private sealed class PendingCommit
            {
                public Action Action { get; }
                public CancellationToken Token { get; }
                public TaskCompletionSource<bool> Completion { get; } = new TaskCompletionSource<bool>();

                public PendingCommit(Action action, CancellationToken token)
                {
                    Action = action;
                    Token = token;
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
