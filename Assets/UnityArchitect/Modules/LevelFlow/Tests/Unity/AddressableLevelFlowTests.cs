using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityArchitect.Platforms.Unity.Resource;
using UnityArchitect.Systems.LevelFlow;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.LevelFlow.Tests
{
    public sealed class AddressableLevelFlowTests
    {
        private static readonly LevelSelection First = new LevelSelection("campaign", 1, "levels/level-01");
        private GameObject _parent;
        private FakeResources _resources;

        [SetUp]
        public void SetUp()
        {
            _parent = new GameObject("LevelParent");
            _resources = new FakeResources();
        }

        [TearDown]
        public void TearDown()
        {
            _resources.DestroyRemaining();
            UnityEngine.Object.DestroyImmediate(_parent);
        }

        [Test]
        public async Task StartAndExit_InstantiateUnderTheParentAndReleaseTheInstance()
        {
            var flow = new Flow(_resources, _parent.transform);

            Assert.That(await flow.StartAsync(First), Is.True);
            Assert.That(_resources.LastKey, Is.EqualTo(First.ContentKey));
            Assert.That(flow.Configured.transform.parent, Is.SameAs(_parent.transform));
            Assert.That(flow.Configured != null, Is.True);

            await flow.ExitAsync();

            Assert.That(_resources.Handles[0].IsReleased, Is.True);
            Assert.That(flow.Unbound, Is.EqualTo(1));
        }

        [Test]
        public async Task Exit_WhenTheLevelWasDestroyedOutsideTheFlow_UnbindsAndReleasesWithoutThrowing()
        {
            var flow = new Flow(_resources, null);
            await flow.StartAsync(First);
            // Leaving Play Mode or quitting destroys scene objects before the asynchronous route release runs.
            UnityEngine.Object.DestroyImmediate(flow.Configured);

            await flow.ExitAsync();

            Assert.That(flow.Unbound, Is.EqualTo(1));
            Assert.That(flow.UnboundInstanceWasDestroyed, Is.True);
            Assert.That(_resources.Handles[0].IsReleased, Is.True);
        }

        [Test]
        public async Task Retry_ReleasesThePreviousInstanceBeforeCreatingTheNext()
        {
            var flow = new Flow(_resources, _parent.transform);
            await flow.StartAsync(First);
            flow.ReportLose(flow.Run.Id);

            Assert.That(await flow.RetryAsync(), Is.True);

            Assert.That(_resources.Handles, Has.Count.EqualTo(2));
            Assert.That(_resources.Handles[0].IsReleased, Is.True);
            Assert.That(_resources.Handles[1].IsReleased, Is.False);
            await flow.ExitAsync();
        }

        [Test]
        public async Task Configure_WhenItFails_ReleasesTheInstanceAndAllowsRetry()
        {
            var flow = new Flow(_resources, _parent.transform) { FailConfigure = true };

            Assert.ThrowsAsync<InvalidOperationException>(async () => await flow.StartAsync(First));

            Assert.That(flow.State, Is.EqualTo(LevelFlowState.LoadFailed));
            Assert.That(_resources.Handles[0].IsReleased, Is.True);
            flow.FailConfigure = false;
            Assert.That(await flow.RetryAsync(), Is.True);
            await flow.ExitAsync();
        }

        [Test]
        public async Task Exit_WhenTheInstanceStaysPending_KeepsItAndRetriesOnlyTheRelease()
        {
            var flow = new Flow(_resources, _parent.transform);
            await flow.StartAsync(First);
            _resources.Handles[0].StayPending = true;

            Assert.ThrowsAsync<InvalidOperationException>(() => flow.ExitAsync());
            Assert.That(flow.HasPendingCleanup, Is.True);

            _resources.Handles[0].StayPending = false;
            await flow.ExitAsync();

            Assert.That(flow.HasPendingCleanup, Is.False);
            Assert.That(_resources.Handles[0].IsReleased, Is.True);
            Assert.That(flow.Unbound, Is.EqualTo(1));
        }

        [Test]
        public async Task Exit_WhenUnbindFails_StillReleasesTheInstanceAndReportsTheFailure()
        {
            var flow = new Flow(_resources, _parent.transform);
            await flow.StartAsync(First);
            flow.FailUnbind = true;

            Assert.ThrowsAsync<InvalidOperationException>(() => flow.ExitAsync());

            Assert.That(_resources.Handles[0].IsReleased, Is.True);
            Assert.That(flow.HasPendingCleanup, Is.False);
        }

        [Test]
        public async Task Exit_WhenBoundContentStaysPending_KeepsTheLevelAndUnbindsAgainOnRetry()
        {
            var flow = new Flow(_resources, _parent.transform);
            await flow.StartAsync(First);
            flow.UnbindsUntilClean = 2;

            Assert.ThrowsAsync<InvalidOperationException>(() => flow.ExitAsync());
            Assert.That(_resources.Handles[0].IsReleased, Is.False);
            Assert.That(flow.HasPendingCleanup, Is.True);

            await flow.ExitAsync();

            Assert.That(flow.Unbound, Is.EqualTo(2));
            Assert.That(_resources.Handles[0].IsReleased, Is.True);
        }

        [Test]
        public async Task Start_WithoutAParent_PutsTheLevelAtTheSceneRoot()
        {
            var flow = new Flow(_resources, null);

            Assert.That(await flow.StartAsync(First), Is.True);

            Assert.That(flow.Configured.transform.parent, Is.Null);
            await flow.ExitAsync();
            Assert.That(_resources.Handles[0].IsReleased, Is.True);
        }

        // Test flow on the Unity main thread.
        private sealed class Flow : AddressableLevelFlowBase
        {
            public Flow(IUnityResourceService resources, Transform parent)
                : base(new Progression(), resources, parent)
            {
            }

            public bool FailConfigure { get; set; }
            public bool FailUnbind { get; set; }
            public int UnbindsUntilClean { get; set; }

            protected override bool HasPendingUnbind => Unbound < UnbindsUntilClean;
            public GameObject Configured { get; private set; }
            public int Unbound { get; private set; }
            public bool UnboundInstanceWasDestroyed { get; private set; }

            protected override Task ConfigureLevelAsync(LevelRun run, GameObject instance, CancellationToken token)
            {
                Configured = instance;
                return FailConfigure
                    ? Task.FromException(new InvalidOperationException("Configure failed."))
                    : Task.CompletedTask;
            }

            protected override Task UnbindLevelAsync(LevelRun run, GameObject instance)
            {
                Unbound++;
                UnboundInstanceWasDestroyed = instance == null;
                return FailUnbind
                    ? Task.FromException(new InvalidOperationException("Unbind failed."))
                    : Task.CompletedTask;
            }

            protected override void BeginGameplay(LevelRun run)
            {
            }
        }

        private sealed class Progression : ILevelProgression
        {
            public Task<LevelSelection> CommitWinAsync(LevelRun run, CancellationToken cancellationToken)
            {
                return Task.FromResult<LevelSelection>(null);
            }
        }

        private sealed class FakeResources : IUnityResourceService
        {
            public List<Handle> Handles { get; } = new List<Handle>();
            public string LastKey { get; private set; }

            public Task<IUnityResourceInstanceHandle> InstantiateHandleAsync(string key, Transform parent = null,
                bool instantiateInWorldSpace = false, CancellationToken cancellationToken = default)
            {
                LastKey = key;
                var instance = new GameObject(key);
                instance.transform.SetParent(parent, instantiateInWorldSpace);
                var handle = new Handle(key, instance);
                Handles.Add(handle);
                return Task.FromResult<IUnityResourceInstanceHandle>(handle);
            }

            public void DestroyRemaining()
            {
                foreach (Handle handle in Handles)
                {
                    handle.Release();
                }
            }
        }

        private sealed class Handle : IUnityResourceInstanceHandle
        {
            public Handle(string key, GameObject instance)
            {
                Key = key;
                Instance = instance;
            }

            public string Key { get; }
            // Like the real handle: reading a level destroyed outside the handle throws.
            public GameObject Instance
            {
                get
                {
                    if (!IsReleased && _instance == null)
                    {
                        throw new InvalidOperationException(
                            $"Resource instance '{Key}' was destroyed outside its ownership handle.");
                    }

                    return _instance;
                }
                private set => _instance = value;
            }

            private GameObject _instance;
            public bool IsReleased { get; private set; }
            public bool StayPending { get; set; }

            public void Release()
            {
                if (IsReleased || StayPending)
                {
                    return;
                }

                IsReleased = true;
                if (_instance != null)
                {
                    UnityEngine.Object.DestroyImmediate(_instance);
                }

                _instance = null;
            }

            public void Dispose() => Release();
        }
    }
}
