using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.Lifecycle;
using UnityArchitect.Platforms.Unity.Resource;
using UnityArchitect.Platforms.Unity.Scene;
using UnityArchitect.Systems.Threading;

namespace UnityArchitect.Platforms.Unity.Pooling.Tests
{
    [TestFixture]
    public sealed class UnityGameObjectPoolServiceTests
    {
        private GameObject _host;
        private IApplication _application;
        private IUnityGameObjectPoolService _pool;
        private RecordingResources _resources;
        private RecordingDispatcher _dispatcher;
        private ISceneServiceLifetime _lifetime;

        [SetUp]
        public void SetUp()
        {
            _host = new GameObject("PoolingTestHost");
            _resources = new RecordingResources();
            _dispatcher = new RecordingDispatcher();
            ApplicationBuilder builder = new ApplicationBuilder();
            builder.Services.AddSingleton<IUnityResourceService>(_resources);
            builder.Services.AddSingleton<IMainThreadDispatcher>(_dispatcher);
            builder.Services.AddSceneScopedUnityGameObjectPooling(_host.transform);
            _application = builder.Build();
            _pool = _application.Services.GetRequiredService<IUnityGameObjectPoolService>();
            _lifetime = _application.Services.GetServices<ISceneServiceLifetime>()[0];
        }

        [TearDown]
        public void TearDown()
        {
            try
            {
                _application.Dispose();
            }
            finally
            {
                foreach (RecordingHandle handle in _resources.Handles)
                {
                    if (handle.Instance != null)
                    {
                        UnityEngine.Object.DestroyImmediate(handle.Instance);
                    }
                }
                UnityEngine.Object.DestroyImmediate(_host);
            }
        }

        [Test]
        public async Task RentInactiveAsync_WhenPreloaded_ReusesWithoutCreationAndHonorsActivation()
        {
            await _lifetime.InitializeAsync(CancellationToken.None);
            await _pool.PreloadAsync("test/orb", 1, 1);
            GameObject instance = await _pool.RentInactiveAsync("test/orb", _host.transform, 1);
            Assert.That(instance.activeSelf, Is.False);
            Assert.That(instance.transform.parent, Is.SameAs(_host.transform));
            await _pool.ReturnAsync(instance);
            Assert.That(_pool.TryRent("test/orb", out GameObject active, _host.transform, 1), Is.True);
            Assert.That(active, Is.SameAs(instance));
            Assert.That(active.activeSelf, Is.True);
            Assert.That(_pool.TryReturn(active), Is.True);
            Assert.That(_resources.Handles.Count, Is.EqualTo(1));
            await _pool.ClearInactiveAsync("test/orb");
            Assert.That(_pool.PoolCount, Is.Zero);
            Assert.That(_resources.Handles[0].ReleaseCalls, Is.EqualTo(1));
        }

        [Test]
        public async Task ReturnAsync_WhenRetentionExceeded_ReleasesOnlyOverflow()
        {
            GameObject first = await _pool.RentAsync("test/orb", maximumRetained: 1);
            GameObject second = await _pool.RentAsync("test/orb", maximumRetained: 1);
            await _pool.ReturnAsync(first);
            await _pool.ReturnAsync(second);
            Assert.That(_pool.InstanceCount, Is.EqualTo(1));
            Assert.That(_resources.Handles[1].ReleaseCalls, Is.EqualTo(1));
            await _pool.ReleaseAllAsync();
            Assert.That(_resources.Handles[0].ReleaseCalls, Is.EqualTo(1));
        }

        [Test]
        public async Task TryReturn_WhenForeignOrDuplicate_RejectsWithoutChangingOwnership()
        {
            GameObject instance = await _pool.RentAsync("test/orb");
            Assert.Throws<InvalidOperationException>(() => _pool.TryReturn(_host));
            Assert.That(_pool.TryReturn(instance), Is.True);
            Assert.Throws<InvalidOperationException>(() => _pool.TryReturn(instance));
            Assert.That(_pool.InstanceCount, Is.EqualTo(1));
            Assert.That(_resources.Handles[0].ReleaseCalls, Is.Zero);
        }

        [Test]
        public async Task TryRent_WhenUnavailableOrOffThread_DoesNotCreateOrLoseOwnership()
        {
            Assert.That(_pool.TryRent("test/empty", out GameObject unused), Is.False);
            Assert.That(_resources.Handles.Count, Is.Zero);
            await _pool.PreloadAsync("test/orb", 1);
            _dispatcher.IsMainThread = false;
            Assert.Throws<InvalidOperationException>(() => _pool.TryRent("test/orb", out unused));
            _dispatcher.IsMainThread = true;
            Assert.That(_pool.InstanceCount, Is.EqualTo(1));
        }

        [Test]
        public async Task PreloadAsync_WhenPolicyConflicts_RejectsBeforeNewCreation()
        {
            await _pool.PreloadAsync("test/orb", 1, 1);
            await ExpectFailure<InvalidOperationException>(() => _pool.PreloadAsync("test/orb", 2, 2));
            await ExpectFailure<ArgumentException>(() => _pool.PreloadAsync(" ", 1));
            await ExpectFailure<ArgumentOutOfRangeException>(() => _pool.PreloadAsync("test/new", 2, 1));
            Assert.That(_resources.Handles.Count, Is.EqualTo(1));
            Assert.That(_pool.PoolCount, Is.EqualTo(1));
        }

        [Test]
        public async Task PreloadAsync_WhenSecondCreationFails_PreservesCommittedFirstObject()
        {
            _resources.FailCreationAt = 2;
            await ExpectFailure<InvalidOperationException>(() => _pool.PreloadAsync("test/orb", 2, 2));
            Assert.That(_pool.InstanceCount, Is.EqualTo(1));
            Assert.That(_pool.TryRent("test/orb", out GameObject instance, maximumRetained: 2), Is.True);
            Assert.That(instance, Is.SameAs(_resources.Handles[0].Instance));
            Assert.That(_pool.TryReturn(instance), Is.True);
        }

        [Test]
        public async Task PreloadAsync_WhenFirstCreationFails_RemovesEmptyBucketAndAllowsRetry()
        {
            _resources.FailCreationAt = 1;
            await ExpectFailure<InvalidOperationException>(() => _pool.PreloadAsync("test/orb", 1));
            Assert.That(_pool.PoolCount, Is.Zero);
            _resources.FailCreationAt = 0;
            await _pool.PreloadAsync("test/orb", 1);
            Assert.That(_pool.InstanceCount, Is.EqualTo(1));
        }

        [Test]
        public async Task RentAsync_WhenCanceledBeforeCommit_ReleasesUncommittedHandle()
        {
            using (CancellationTokenSource cancellation = new CancellationTokenSource())
            {
                _resources.AfterCreate = cancellation.Cancel;
                await ExpectFailure<OperationCanceledException>(() => _pool.RentAsync(
                    "test/orb", cancellationToken: cancellation.Token));
                Assert.That(_pool.InstanceCount, Is.Zero);
                Assert.That(_pool.PoolCount, Is.Zero);
                Assert.That(_resources.Handles[0].ReleaseCalls, Is.EqualTo(1));
            }
        }

        [Test]
        public async Task RentInactiveAsync_WhenReusedRentCanceled_RestoresInactiveOwnership()
        {
            await _pool.PreloadAsync("test/orb", 1);
            using (CancellationTokenSource cancellation = new CancellationTokenSource())
            {
                _dispatcher.AfterInvoke = cancellation.Cancel;
                await ExpectFailure<OperationCanceledException>(() => _pool.RentInactiveAsync(
                    "test/orb", cancellationToken: cancellation.Token));
                _dispatcher.AfterInvoke = null;
                Assert.That(_pool.TryRent("test/orb", out GameObject instance), Is.True);
                Assert.That(_resources.Handles.Count, Is.EqualTo(1));
                Assert.That(_pool.TryReturn(instance), Is.True);
            }
        }

        [Test]
        public async Task ReturnAsync_WhenBorrowedObjectDestroyed_ReleasesItsHandleOnce()
        {
            GameObject instance = await _pool.RentAsync("test/orb");
            UnityEngine.Object.DestroyImmediate(instance);
            await _pool.ReturnAsync(instance);
            Assert.That(_pool.InstanceCount, Is.Zero);
            Assert.That(_pool.PoolCount, Is.Zero);
            Assert.That(_resources.Handles[0].ReleaseCalls, Is.EqualTo(1));
        }

        [Test]
        public async Task ReleaseAllAsync_WhenOneReleaseFails_ContinuesAndReportsFailure()
        {
            await _pool.PreloadAsync("test/orb", 3);
            _resources.Handles[0].FailRelease = true;
            await ExpectFailure<AggregateException>(() => _pool.ReleaseAllAsync());
            foreach (RecordingHandle handle in _resources.Handles)
            {
                Assert.That(handle.ReleaseCalls, Is.EqualTo(1));
            }
            Assert.That(_pool.InstanceCount, Is.Zero);
            Assert.That(_pool.PoolCount, Is.Zero);
            await _pool.ReleaseAllAsync();
        }

        [UnityTest]
        public IEnumerator ShutdownAsync_WhenCreationPending_WaitsAndRejectsLateCommit()
        {
            _resources.Pending = new TaskCompletionSource<IUnityResourceInstanceHandle>();
            Task<GameObject> rent = _pool.RentAsync("test/orb");
            Task shutdown = _lifetime.ShutdownAsync(CancellationToken.None).AsTask();
            Assert.That(shutdown.IsCompleted, Is.False);
            RecordingHandle handle = _resources.Handles[0];
            _resources.Pending.SetResult(handle);
            float deadline = Time.realtimeSinceStartup + 5f;
            while ((!rent.IsCompleted || !shutdown.IsCompleted) && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }
            Assert.That(shutdown.Status, Is.EqualTo(TaskStatus.RanToCompletion));
            Assert.That(rent.IsFaulted, Is.True);
            Assert.That(rent.Exception.GetBaseException(), Is.TypeOf<InvalidOperationException>());
            Assert.That(handle.ReleaseCalls, Is.EqualTo(1));
            Assert.That(_pool.InstanceCount, Is.Zero);
        }

        [Test]
        public async Task ShutdownAsync_WhenRepeated_ReleasesInstancesAndPreservesHost()
        {
            await _pool.PreloadAsync("test/orb", 2);
            await _lifetime.ShutdownAsync(CancellationToken.None);
            await _lifetime.ShutdownAsync(CancellationToken.None);
            await ExpectFailure<InvalidOperationException>(() => _pool.RentAsync("test/orb"));
            _application.Dispose();
            Assert.That(_host != null, Is.True);
            Assert.That(_host.transform.childCount, Is.Zero);
            foreach (RecordingHandle handle in _resources.Handles)
            {
                Assert.That(handle.ReleaseCalls, Is.EqualTo(1));
            }
        }

        [Test]
        public async Task ClearInactiveAsync_WhenInstanceIsRented_ReleasesOnlyInactiveInstances()
        {
            GameObject rented = await _pool.RentAsync("test/orb", maximumRetained: 2);
            GameObject idle = await _pool.RentAsync("test/orb", maximumRetained: 2);
            await _pool.ReturnAsync(idle);

            await _pool.ClearInactiveAsync("test/orb");

            Assert.That(_pool.InstanceCount, Is.EqualTo(1));
            Assert.That(_pool.PoolCount, Is.EqualTo(1));
            Assert.That(_resources.Handles[0].ReleaseCalls, Is.Zero);
            Assert.That(_resources.Handles[1].ReleaseCalls, Is.EqualTo(1));
            Assert.That(rented, Is.Not.Null);
        }

        [Test]
        public async Task ClearInactiveAsync_WhenKeyIsUnknown_LeavesPoolsUntouched()
        {
            await _pool.PreloadAsync("test/orb", 1);

            await _pool.ClearInactiveAsync("test/other");

            Assert.That(_pool.PoolCount, Is.EqualTo(1));
            Assert.That(_pool.InstanceCount, Is.EqualTo(1));
            Assert.That(_resources.Handles[0].ReleaseCalls, Is.Zero);
            await ExpectFailure<ArgumentException>(() => _pool.ClearInactiveAsync(" "));
        }

        private static async Task ExpectFailure<TException>(Func<Task> operation)
            where TException : Exception
        {
            try
            {
                await operation();
            }
            catch (TException)
            {
                return;
            }
            Assert.Fail("Expected failure: " + typeof(TException).Name);
        }

        [Test]
        public async Task LowMemory_WhenRaised_ReleasesIdleInstancesButKeepsRentedOnes()
        {
            FakeLifecycle lifecycle = new FakeLifecycle();
            ApplicationBuilder builder = new ApplicationBuilder();
            builder.Services.AddSingleton<IUnityResourceService>(_resources);
            builder.Services.AddSingleton<IMainThreadDispatcher>(_dispatcher);
            builder.Services.AddSingleton<IUnityLifecycle>(lifecycle);
            builder.Services.AddUnityGameObjectPooling(_host.transform);

            using (IApplication application = builder.Build())
            {
                IUnityGameObjectPoolService pool =
                    application.Services.GetRequiredService<IUnityGameObjectPoolService>();
                await pool.PreloadAsync("test/idle", 2, 2);
                GameObject rented = await pool.RentAsync("test/rented", maximumRetained: 1);
                Assert.That(pool.InstanceCount, Is.EqualTo(3));

                lifecycle.RaiseLowMemory();
                await WaitUntilAsync(() => pool.InstanceCount == 1);

                Assert.That(pool.InstanceCount, Is.EqualTo(1));
                Assert.That(rented != null, Is.True);
                Assert.That(pool.TryReturn(rented), Is.True);
                Assert.That(lifecycle.LowMemorySubscribers, Is.EqualTo(1));
            }

            Assert.That(lifecycle.LowMemorySubscribers, Is.Zero);
        }

        private static async Task WaitUntilAsync(Func<bool> condition)
        {
            DateTime deadline = DateTime.UtcNow.AddSeconds(2);
            while (!condition() && DateTime.UtcNow < deadline)
            {
                await Task.Yield();
            }
        }

        private sealed class FakeLifecycle : IUnityLifecycle
        {
            private Action _lowMemory;

            public int LowMemorySubscribers =>
                _lowMemory?.GetInvocationList().Length ?? 0;

            public bool HasFocus => true;
            public bool IsPaused => false;
            public bool IsQuitting => false;
            public event Action Updated { add { } remove { } }
            public event Action LateUpdated { add { } remove { } }
            public event Action FixedUpdated { add { } remove { } }
            public event Action<bool> FocusChanged { add { } remove { } }
            public event Action<bool> PauseChanged { add { } remove { } }
            public event Action Quitting { add { } remove { } }

            public event Action LowMemory
            {
                add => _lowMemory += value;
                remove => _lowMemory -= value;
            }

            public void RaiseLowMemory()
            {
                _lowMemory?.Invoke();
            }
        }

        private sealed class RecordingResources : IUnityResourceService
        {
            public readonly List<RecordingHandle> Handles = new List<RecordingHandle>();
            public int FailCreationAt;
            public int CreationCalls;
            public Action AfterCreate;
            public TaskCompletionSource<IUnityResourceInstanceHandle> Pending;

            public Task<IUnityResourceInstanceHandle> InstantiateHandleAsync(
                string key, Transform parent = null, bool instantiateInWorldSpace = false,
                CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (++CreationCalls == FailCreationAt)
                {
                    throw new InvalidOperationException("Controlled creation failure.");
                }
                GameObject instance = new GameObject("PoolingTestInstance");
                instance.transform.SetParent(parent, false);
                RecordingHandle handle = new RecordingHandle(key, instance);
                Handles.Add(handle);
                AfterCreate?.Invoke();
                return Pending == null
                    ? Task.FromResult<IUnityResourceInstanceHandle>(handle)
                    : Pending.Task;
            }

            public async Task<GameObject> InstantiateAsync(
                string key, Transform parent = null, bool instantiateInWorldSpace = false,
                CancellationToken cancellationToken = default)
            {
                return (await InstantiateHandleAsync(
                    key, parent, instantiateInWorldSpace, cancellationToken)).Instance;
            }

            public void ReleaseInstance(GameObject instance)
            {
                foreach (RecordingHandle handle in Handles)
                {
                    if (ReferenceEquals(handle.Instance, instance))
                    {
                        handle.Release();
                        return;
                    }
                }
                throw new InvalidOperationException("Unknown controlled resource instance.");
            }
        }

        private sealed class RecordingHandle : IUnityResourceInstanceHandle
        {
            public string Key { get; }
            public GameObject Instance { get; }
            public bool IsReleased { get; private set; }
            public int ReleaseCalls;
            public bool FailRelease;

            public RecordingHandle(string key, GameObject instance)
            {
                Key = key;
                Instance = instance;
            }

            public void Release()
            {
                ReleaseCalls++;
                IsReleased = true;
                if (Instance != null)
                {
                    UnityEngine.Object.DestroyImmediate(Instance);
                }
                if (FailRelease)
                {
                    throw new InvalidOperationException("Controlled terminal release failure.");
                }
            }

            public void Dispose()
            {
                if (!IsReleased)
                {
                    Release();
                }
            }
        }

        private sealed class RecordingDispatcher : IMainThreadDispatcher
        {
            public bool IsMainThread { get; set; } = true;
            public Action AfterInvoke;

            public bool TryPost(Action action)
            {
                action();
                return true;
            }

            public void Post(Action action)
            {
                action();
            }

            public Task InvokeAsync(Action action, CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                action();
                AfterInvoke?.Invoke();
                return Task.CompletedTask;
            }

            public Task<TResult> InvokeAsync<TResult>(
                Func<TResult> function, CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                return Task.FromResult(function());
            }
        }
    }
}
