using System;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Game.Persistent.ApplicationUi;
using NUnit.Framework;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Presentation;
using UnityArchitect.Systems.Presentation;

namespace Game.Tests.Persistent.ApplicationUi
{
    public sealed class ApplicationUiScopeLifetimeTests
    {
        [Test]
        public async Task InitializeAndShutdown_WhenRepeated_OwnsScopeOnce()
        {
            GameObject owner = new GameObject("ApplicationUiScope");

            try
            {
                UnityUIScope scope = owner.AddComponent<UnityUIScope>();
                ApplicationUiScopeLifetime lifetime =
                    new ApplicationUiScopeLifetime(
                        scope,
                        new EmptyServiceProvider());

                await lifetime.InitializeAsync().AsTask();
                await lifetime.InitializeAsync().AsTask();

                Assert.That(scope.IsInitialized, Is.True);
                Assert.That(scope.IsEntered, Is.True);

                await lifetime.ShutdownAsync().AsTask();
                await lifetime.ShutdownAsync().AsTask();

                Assert.That(scope.IsInitialized, Is.False);
                Assert.That(scope.IsEntered, Is.False);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(owner);
            }
        }

        [Test]
        public async Task Shutdown_WhenCancellationRequested_StillReleasesScope()
        {
            GameObject owner = new GameObject("ApplicationUiScope");

            try
            {
                UnityUIScope scope = owner.AddComponent<UnityUIScope>();
                ApplicationUiScopeLifetime lifetime =
                    new ApplicationUiScopeLifetime(
                        scope,
                        new EmptyServiceProvider());
                await lifetime.InitializeAsync().AsTask();
                using (CancellationTokenSource source =
                       new CancellationTokenSource())
                {
                    source.Cancel();
                    await lifetime.ShutdownAsync(source.Token).AsTask();
                }

                Assert.That(scope.IsInitialized, Is.False);
                Assert.That(scope.IsEntered, Is.False);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(owner);
            }
        }

        [Test]
        public async Task Shutdown_WhenParticipantExitReenters_OwnsCleanupOnce()
        {
            GameObject owner = new GameObject("ApplicationUiScope");
            try
            {
                UnityUIScope scope = owner.AddComponent<UnityUIScope>();
                RecordingParticipant participant = owner.AddComponent<RecordingParticipant>();
                ApplicationUiScopeLifetime lifetime = new ApplicationUiScopeLifetime(scope, new EmptyServiceProvider());
                await lifetime.InitializeAsync();
                Task nested = null;
                bool completedDuringExit = true;
                participant.OnExit = () =>
                {
                    nested = lifetime.ShutdownAsync().AsTask();
                    completedDuringExit = nested.IsCompleted;
                };

                await lifetime.ShutdownAsync();
                Assert.That(nested, Is.Not.Null);
                await nested;
                Assert.That(completedDuringExit, Is.False);
                Assert.That(participant.ExitCount, Is.EqualTo(1));
                Assert.That(participant.DisposeCount, Is.EqualTo(1));
                Assert.That(scope.IsInitialized, Is.False);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(owner);
            }
        }

        [Test]
        public async Task Shutdown_WhenParticipantInitializationReenters_SettlesBeforeDisposal()
        {
            GameObject owner = new GameObject("ApplicationUiScope");
            try
            {
                UnityUIScope scope = owner.AddComponent<UnityUIScope>();
                RecordingParticipant participant = owner.AddComponent<RecordingParticipant>();
                ApplicationUiScopeLifetime lifetime = new ApplicationUiScopeLifetime(scope, new EmptyServiceProvider());
                Task shutdown = null;
                bool completedDuringInitialize = true;
                participant.OnInitialize = () =>
                {
                    shutdown = lifetime.ShutdownAsync().AsTask();
                    completedDuringInitialize = shutdown.IsCompleted;
                };

                await Game.Tests.AsyncAssert.CatchAsync<OperationCanceledException>(() => lifetime.InitializeAsync().AsTask());
                Assert.That(shutdown, Is.Not.Null);
                await shutdown;
                Assert.That(completedDuringInitialize, Is.False);
                Assert.That(participant.EnterCount, Is.Zero);
                Assert.That(participant.DisposeCount, Is.EqualTo(1));
                Assert.That(scope.IsInitialized, Is.False);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(owner);
            }
        }

        private sealed class RecordingParticipant : MonoBehaviour, IUiScopeParticipant
        {
            public int Order => 0;
            public Action OnInitialize { get; set; }
            public Action OnExit { get; set; }
            public int EnterCount { get; private set; }
            public int ExitCount { get; private set; }
            public int DisposeCount { get; private set; }
            public void Initialize(IServiceProvider serviceProvider) => OnInitialize?.Invoke();
            public void Enter() => EnterCount++;
            public void Exit()
            {
                ExitCount++;
                OnExit?.Invoke();
            }
            public void Dispose() => DisposeCount++;
        }

        private sealed class EmptyServiceProvider : IServiceProvider
        {
            public object GetService(Type serviceType)
            {
                return null;
            }
        }
    }
}
