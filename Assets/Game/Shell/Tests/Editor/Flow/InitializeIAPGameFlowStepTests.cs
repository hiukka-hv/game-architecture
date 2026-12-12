using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEditor;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.GameFlow;
using UnityArchitect.Systems.IAP;

namespace Game.Flow.Tests
{
    public sealed class InitializeIAPGameFlowStepTests
    {
        private const string StepPath =
            "Assets/Game/Shell/Shared/Configs/Flow/Steps/" +
            "InitializeIAPGameFlowStep.asset";

        [Test]
        public async Task Execute_InitializesBeforeRetryingPendingOrders()
        {
            InitializeIAPGameFlowStep step = AssetDatabase
                .LoadAssetAtPath<InitializeIAPGameFlowStep>(StepPath);
            Assert.That(step, Is.Not.Null);
            RecordingIAPService service = new RecordingIAPService();
            ApplicationBuilder builder = new ApplicationBuilder();
            builder.Services.AddSingleton<ISharedServiceProvider>(
                new TestSharedServiceProvider(service));

            using (IApplication application = builder.Build())
            {
                await step.ExecuteAsync(
                        new GameFlowContext(
                            application.Services,
                            application.Services.GetRequiredService<
                                ISharedServiceProvider>()))
                    .AsTask();
            }

            Assert.That(
                service.Operations,
                Is.EqualTo(new[] { "initialize", "retry-pending" }));
        }

        [Test]
        public void Execute_WhenCancelled_DoesNotRetryPendingOrders()
        {
            InitializeIAPGameFlowStep step = AssetDatabase
                .LoadAssetAtPath<InitializeIAPGameFlowStep>(StepPath);
            RecordingIAPService service = new RecordingIAPService();
            ApplicationBuilder builder = new ApplicationBuilder();
            builder.Services.AddSingleton<ISharedServiceProvider>(
                new TestSharedServiceProvider(service));
            using (IApplication application = builder.Build())
            using (CancellationTokenSource cancellation =
                   new CancellationTokenSource())
            {
                cancellation.Cancel();
                Assert.CatchAsync<OperationCanceledException>(
                    async () => await step.ExecuteAsync(
                            new GameFlowContext(
                                application.Services,
                                application.Services.GetRequiredService<
                                    ISharedServiceProvider>()),
                            cancellation.Token)
                        .AsTask().ConfigureAwait(false));
            }

            Assert.That(service.Operations, Is.Empty);
        }

        private sealed class TestSharedServiceProvider :
            ISharedServiceProvider
        {
            private readonly IIAPService _service;

            public TestSharedServiceProvider(IIAPService service)
            {
                _service = service;
            }

            public object GetService(Type serviceType)
            {
                return serviceType == typeof(IIAPService)
                    ? _service
                    : null;
            }
        }

        private sealed class RecordingIAPService : IIAPService
        {
            public List<string> Operations { get; } = new List<string>();

            public IAPServiceSnapshot Current { get; } =
                new IAPServiceSnapshot(
                    IAPServiceState.Ready,
                    Array.Empty<IAPProductSnapshot>(),
                    true,
                    0,
                    string.Empty);

            public event Action<IAPServiceSnapshot> Changed
            {
                add { }
                remove { }
            }

            public event Action<IAPPurchaseResult> PurchaseCompleted
            {
                add { }
                remove { }
            }

            public Task InitializeAsync(
                CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                Operations.Add("initialize");
                return Task.CompletedTask;
            }

            public Task<IAPPurchaseResult> PurchaseAsync(
                string productId,
                CancellationToken cancellationToken = default)
            {
                throw new NotSupportedException();
            }

            public Task<IAPRestoreResult> RestoreAsync(
                CancellationToken cancellationToken = default)
            {
                throw new NotSupportedException();
            }

            public Task RetryPendingAsync(
                CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                Operations.Add("retry-pending");
                return Task.CompletedTask;
            }
        }
    }
}
