using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.Scene;
using UnityArchitect.Systems.Scene;

namespace UnityArchitect.Platforms.Unity.Scene.Tests
{
    [TestFixture]
    [Timeout(5000)]
    public sealed class UnitySceneServiceScopeTests
    {
        [Test]
        public async Task InitializeAsync_WhenLifetimeFails_CleansAttemptedLifetimesAndPreservesFailure()
        {
            List<string> calls = new List<string>();
            InvalidOperationException initializationFailure =
                new InvalidOperationException("initialization failed");
            InvalidOperationException failingCleanupFailure =
                new InvalidOperationException("failing cleanup failed");
            InvalidOperationException firstCleanupFailure =
                new InvalidOperationException("first cleanup failed");
            StubLifetime first = new StubLifetime(
                "first",
                calls,
                null,
                firstCleanupFailure);
            StubLifetime middle = new StubLifetime("middle", calls);
            StubLifetime failing = new StubLifetime(
                "failing",
                calls,
                initializationFailure,
                failingCleanupFailure);

            ScopeFixture fixture = CreateFixture(first, middle, failing);

            try
            {
                AggregateException caught = null;

                try
                {
                    await fixture.Root.InitializeAsync(
                        fixture.Application.Services);
                }
                catch (AggregateException exception)
                {
                    caught = exception;
                }

                Assert.That(caught, Is.Not.Null);
                Assert.That(
                    caught.InnerExceptions[0],
                    Is.SameAs(initializationFailure));
                Assert.That(
                    caught.InnerExceptions[1],
                    Is.TypeOf<AggregateException>());

                AggregateException cleanup =
                    (AggregateException)caught.InnerExceptions[1];

                Assert.That(
                    cleanup.InnerExceptions,
                    Is.EqualTo(
                        new Exception[]
                        {
                            failingCleanupFailure,
                            firstCleanupFailure
                        }));
                Assert.That(
                    calls,
                    Is.EqualTo(
                        new[]
                        {
                            "initialize:first",
                            "initialize:middle",
                            "initialize:failing",
                            "shutdown:failing",
                            "shutdown:middle",
                            "shutdown:first"
                        }));
                Assert.That(first.ShutdownCount, Is.EqualTo(1));
                Assert.That(middle.ShutdownCount, Is.EqualTo(1));
                Assert.That(failing.ShutdownCount, Is.EqualTo(1));
            }
            finally
            {
                await fixture.DisposeAsync();
            }
        }

        [Test]
        public async Task InitializeAsync_WhenLifetimeCancels_CleansCancellingAndEarlierLifetimes()
        {
            List<string> calls = new List<string>();

            using CancellationTokenSource cancellationSource =
                new CancellationTokenSource();

            StubLifetime first = new StubLifetime("first", calls);
            StubLifetime cancelling = new StubLifetime(
                "cancelling",
                calls,
                cancellationSource: cancellationSource);
            ScopeFixture fixture = CreateFixture(first, cancelling);

            try
            {
                OperationCanceledException caught = null;

                try
                {
                    await fixture.Root.InitializeAsync(
                        fixture.Application.Services,
                        cancellationSource.Token);
                }
                catch (OperationCanceledException exception)
                {
                    caught = exception;
                }

                Assert.That(caught, Is.Not.Null);
                Assert.That(
                    calls,
                    Is.EqualTo(
                        new[]
                        {
                            "initialize:first",
                            "initialize:cancelling",
                            "shutdown:cancelling",
                            "shutdown:first"
                        }));
                Assert.That(first.ShutdownCount, Is.EqualTo(1));
                Assert.That(cancelling.ShutdownCount, Is.EqualTo(1));
            }
            finally
            {
                await fixture.DisposeAsync();
            }
        }

        [Test]
        public async Task InitializeAsync_WhenParentOwnsLifetime_DoesNotClaimItsLifecycle()
        {
            List<string> calls = new List<string>();
            StubLifetime parentLifetime = new StubLifetime(
                "parent",
                calls);
            ScopeFixture fixture = CreateFixtureWithParent(parentLifetime);

            try
            {
                await fixture.Root.InitializeAsync(
                    fixture.Application.Services);
                await fixture.Root.ShutdownAsync();

                Assert.That(calls, Is.Empty);
                Assert.That(parentLifetime.ShutdownCount, Is.Zero);
            }
            finally
            {
                await fixture.DisposeAsync();
            }
        }

        private static ScopeFixture CreateFixture(
            params ISceneServiceLifetime[] lifetimes)
        {
            return CreateFixture(
                null,
                lifetimes);
        }

        private static ScopeFixture CreateFixtureWithParent(
            ISceneServiceLifetime parentLifetime)
        {
            return CreateFixture(
                parentLifetime,
                Array.Empty<ISceneServiceLifetime>());
        }

        private static ScopeFixture CreateFixture(
            ISceneServiceLifetime parentLifetime,
            ISceneServiceLifetime[] lifetimes)
        {
            GameObject rootObject = new GameObject("SceneScopeTest");
            UnitySceneRoot root = rootObject.AddComponent<UnitySceneRoot>();

            GameObject scopeObject = new GameObject("LocalScope");
            scopeObject.transform.SetParent(rootObject.transform, false);
            scopeObject.AddComponent<UnityLocalSceneServiceScope>();

            TestInstaller installer =
                scopeObject.AddComponent<TestInstaller>();
            installer.Lifetimes = lifetimes;

            ApplicationBuilder builder = new ApplicationBuilder();
            builder.Modules.Add(new SceneModule(new SceneRegistry()));
            builder.Modules.Add(new UnitySceneModule());
            if (parentLifetime != null)
            {
                builder.Services.AddSingletonToCollection(parentLifetime);
            }

            return new ScopeFixture(
                rootObject,
                root,
                builder.Build());
        }

        private sealed class TestInstaller :
            UnitySceneServiceInstaller
        {
            public ISceneServiceLifetime[] Lifetimes { get; set; }

            protected override void ConfigureServices(
                ServiceCollection services)
            {
                for (int index = 0;
                     index < Lifetimes.Length;
                     index++)
                {
                    services.AddSingletonToCollection(
                        Lifetimes[index]);
                }
            }
        }

        private sealed class StubLifetime :
            ISceneServiceLifetime
        {
            private readonly string _id;
            private readonly List<string> _calls;
            private readonly Exception _initializationException;
            private readonly Exception _shutdownException;
            private readonly CancellationTokenSource _cancellationSource;
            private bool _shutdown;

            public StubLifetime(
                string id,
                List<string> calls,
                Exception initializationException = null,
                Exception shutdownException = null,
                CancellationTokenSource cancellationSource = null)
            {
                _id = id;
                _calls = calls;
                _initializationException = initializationException;
                _shutdownException = shutdownException;
                _cancellationSource = cancellationSource;
            }

            public int ShutdownCount { get; private set; }

            public UniTask InitializeAsync(
                CancellationToken cancellationToken = default)
            {
                _calls.Add($"initialize:{_id}");
                _cancellationSource?.Cancel();
                cancellationToken.ThrowIfCancellationRequested();

                if (_initializationException != null)
                {
                    return UniTask.FromException(
                        _initializationException);
                }

                return UniTask.CompletedTask;
            }

            public UniTask ShutdownAsync(
                CancellationToken cancellationToken = default)
            {
                if (_shutdown)
                {
                    return UniTask.CompletedTask;
                }

                _shutdown = true;
                ShutdownCount++;
                _calls.Add($"shutdown:{_id}");

                if (_shutdownException != null)
                {
                    return UniTask.FromException(
                        _shutdownException);
                }

                return UniTask.CompletedTask;
            }
        }

        private sealed class ScopeFixture
        {
            public ScopeFixture(
                GameObject rootObject,
                UnitySceneRoot root,
                IApplication application)
            {
                RootObject = rootObject;
                Root = root;
                Application = application;
            }

            public GameObject RootObject { get; }

            public UnitySceneRoot Root { get; }

            public IApplication Application { get; }

            public async Task DisposeAsync()
            {
                await Root.ShutdownAsync();
                await Application.ShutdownAsync();
                Application.Dispose();
                UnityEngine.Object.DestroyImmediate(RootObject);
            }
        }
    }
}
