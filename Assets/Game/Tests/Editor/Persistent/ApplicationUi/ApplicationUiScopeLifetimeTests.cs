using System;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Game.Persistent.ApplicationUi;
using NUnit.Framework;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Presentation;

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

        private sealed class EmptyServiceProvider : IServiceProvider
        {
            public object GetService(Type serviceType)
            {
                return null;
            }
        }
    }
}
