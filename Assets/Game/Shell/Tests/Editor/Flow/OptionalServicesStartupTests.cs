using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Game.Flow;
using NUnit.Framework;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.GameFlow;
using UnityArchitect.Systems.Advertising;
using UnityEngine;
using UnityEngine.TestTools;
using UnityArchitect.Systems.Analytics;
using UnityArchitect.Systems.IAP;
using UnityArchitect.Systems.Logging;

namespace Game.Flow.Tests
{
    public sealed class OptionalServicesStartupTests
    {
        [Test]
        [Timeout(5000)]
        public async Task Start_WhenProvidersWait_DoesNotBlockAndCancelsAtShutdown()
        {
            TaskCompletionSource<bool> firstFrame =
                new TaskCompletionSource<bool>();
            RecordingLogService logging = new RecordingLogService();
            RecordingAnalyticsService analytics = new RecordingAnalyticsService
            {
                Initialize = WaitUntilCancelledAsync
            };
            RecordingAdvertisingService advertising =
                new RecordingAdvertisingService
                {
                    Initialize = WaitUntilCancelledAsync
                };
            RecordingIapService iap = new RecordingIapService
            {
                Initialize = WaitUntilCancelledAsync
            };
            OptionalServicesStartup startup = new OptionalServicesStartup(
                logging,
                new SharedServices(analytics, advertising, iap),
                token => firstFrame.Task.AsUniTask()
                    .AttachExternalCancellation(token));

            startup.Start();

            Assert.That(analytics.InitializeCount, Is.Zero);
            Assert.That(advertising.InitializeCount, Is.Zero);
            Assert.That(iap.InitializeCount, Is.Zero);

            firstFrame.SetResult(true);
            await Task.WhenAll(
                analytics.Started,
                advertising.Started,
                iap.Started);

            Assert.That(analytics.InitializeCount, Is.EqualTo(1));
            Assert.That(advertising.InitializeCount, Is.EqualTo(1));
            Assert.That(iap.InitializeCount, Is.EqualTo(1));
            Assert.That(iap.RetryCount, Is.Zero);

            Task shutdown = startup.ShutdownAsync();
            await shutdown;

            Assert.That(shutdown.Status, Is.EqualTo(TaskStatus.RanToCompletion));
            Assert.That(logging.Failures, Is.Empty);
        }

        [Test]
        [Timeout(5000)]
        public async Task Start_WhenOneProviderFails_ContinuesOtherProviders()
        {
            TaskCompletionSource<bool> firstFrame =
                new TaskCompletionSource<bool>();
            RecordingLogService logging = new RecordingLogService();
            RecordingAnalyticsService analytics = new RecordingAnalyticsService
            {
                Initialize = _ => throw new InvalidOperationException("analytics")
            };
            RecordingAdvertisingService advertising =
                new RecordingAdvertisingService();
            RecordingIapService iap = new RecordingIapService();
            OptionalServicesStartup startup = new OptionalServicesStartup(
                logging,
                new SharedServices(analytics, advertising, iap),
                token => firstFrame.Task.AsUniTask()
                    .AttachExternalCancellation(token));

            startup.Start();
            firstFrame.SetResult(true);
            await Task.WhenAll(
                analytics.Started,
                advertising.Started,
                iap.Started);

            Task shutdown = startup.ShutdownAsync();
            await shutdown;

            Assert.That(shutdown.Status, Is.EqualTo(TaskStatus.RanToCompletion));
            Assert.That(analytics.InitializeCount, Is.EqualTo(1));
            Assert.That(advertising.InitializeCount, Is.EqualTo(1));
            Assert.That(iap.InitializeCount, Is.EqualTo(1));
            Assert.That(iap.RetryCount, Is.EqualTo(1));
            Assert.That(logging.Failures.Count, Is.EqualTo(1));
            Assert.That(logging.Failures[0].Message, Is.EqualTo("analytics"));
        }

        [Test]
        public async Task Start_WhenProvidersAreMissing_CompletesWithoutFailures()
        {
            RecordingLogService logging = new RecordingLogService();
            OptionalServicesStartup startup = new OptionalServicesStartup(
                logging,
                new SharedServices(),
                _ => UniTask.CompletedTask);

            startup.Start();
            await startup.ShutdownAsync();

            Assert.That(logging.Failures, Is.Empty);
        }

        [UnityTest]
        public IEnumerator Step_WhenProvidersAreInSharedScope_StartsThemAfterTheFirstFrame()
        {
            yield return new EnterPlayMode();

            var analytics = new RecordingAnalyticsService();
            var advertising = new RecordingAdvertisingService();
            var iap = new RecordingIapService();
            var shared = new SharedServices();
            var builder = new ApplicationBuilder();
            builder.Services.AddSingleton<ILogService>(new RecordingLogService());
            builder.Services.AddSingleton<ISharedServiceProvider>(shared);
            new OptionalServicesStartupModule().ConfigureServices(builder.Services);
            IApplication application = builder.Build();
            var step = ScriptableObject.CreateInstance<StartOptionalServicesGameFlowStep>();

            try
            {
                Assert.That(application.Services.GetService<IAnalyticsService>(), Is.Null);
                shared.Analytics = analytics;
                shared.Advertising = advertising;
                shared.Iap = iap;
                step.ExecuteAsync(new GameFlowContext(application.Services, shared)).GetAwaiter().GetResult();

                Assert.That(analytics.InitializeCount, Is.Zero);
                yield return null;
                yield return null;
                Assert.That(analytics.InitializeCount, Is.EqualTo(1));
                Assert.That(advertising.InitializeCount, Is.EqualTo(1));
                Assert.That(iap.InitializeCount, Is.EqualTo(1));
                Assert.That(iap.RetryCount, Is.EqualTo(1));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(step);
                Task shutdown = application.ShutdownAsync();
                if (shutdown.IsCompleted)
                {
                    shutdown.GetAwaiter().GetResult();
                    application.Dispose();
                }
            }

            yield return new ExitPlayMode();
        }

        private sealed class SharedServices : ISharedServiceProvider
        {
            public SharedServices(IAnalyticsService analytics = null,
                IAdvertisingService advertising = null, IIAPService iap = null)
            {
                Analytics = analytics;
                Advertising = advertising;
                Iap = iap;
            }

            public IAnalyticsService Analytics { get; set; }
            public IAdvertisingService Advertising { get; set; }
            public IIAPService Iap { get; set; }

            public object GetService(Type type)
            {
                if (type == typeof(IAnalyticsService)) return Analytics;
                if (type == typeof(IAdvertisingService)) return Advertising;
                if (type == typeof(IIAPService)) return Iap;
                return null;
            }
        }

        [Test]
        public async Task Start_WhenShutdownAlreadyCompleted_RejectsNewWork()
        {
            OptionalServicesStartup startup = new OptionalServicesStartup(
                new RecordingLogService(),
                new SharedServices());
            await startup.ShutdownAsync();

            Assert.Throws<ObjectDisposedException>(() => startup.Start());
        }

        private static Task WaitUntilCancelledAsync(
            CancellationToken cancellationToken)
        {
            return Task.Delay(Timeout.Infinite, cancellationToken);
        }

        private sealed class RecordingLogService : ILogService
        {
            public List<Exception> Failures { get; } = new List<Exception>();

            public ILogService ForSource(string source) => this;

            public bool IsEnabled(LogLevel level) => true;

            public void Log(LogLevel level, string message)
            {
            }

            public void Log(
                LogLevel level,
                string message,
                Exception exception)
            {
                Failures.Add(exception);
            }
        }

        private sealed class RecordingAnalyticsService : IAnalyticsService
        {
            private readonly TaskCompletionSource<bool> _started =
                new TaskCompletionSource<bool>(
                    TaskCreationOptions.RunContinuationsAsynchronously);

            public Func<CancellationToken, Task> Initialize { get; set; } =
                _ => Task.CompletedTask;

            public int InitializeCount { get; private set; }
            public Task Started => _started.Task;

            public AnalyticsServiceSnapshot Current =>
                throw new NotSupportedException();

            public event Action<AnalyticsServiceSnapshot> Changed
            {
                add { }
                remove { }
            }

            public Task InitializeAsync(
                CancellationToken cancellationToken = default)
            {
                InitializeCount++;
                _started.TrySetResult(true);
                return Initialize(cancellationToken);
            }

            public AnalyticsTrackResult Track(
                string eventName,
                IReadOnlyDictionary<string, AnalyticsValue> properties = null)
            {
                throw new NotSupportedException();
            }

            public AnalyticsTrackResult Track(AnalyticsEventRequest request)
            {
                throw new NotSupportedException();
            }

            public void SetDefaultProperties(
                IReadOnlyDictionary<string, AnalyticsValue> properties)
            {
                throw new NotSupportedException();
            }

            public void SetUserProperty(string name, AnalyticsValue value)
            {
                throw new NotSupportedException();
            }

            public void ClearUserProperty(string name)
            {
                throw new NotSupportedException();
            }

            public void SetUserProperties(
                IReadOnlyList<AnalyticsUserProperty> properties)
            {
                throw new NotSupportedException();
            }

            public Task SetCollectionEnabledAsync(
                bool enabled,
                CancellationToken cancellationToken = default)
            {
                throw new NotSupportedException();
            }

            public Task FlushAsync(
                CancellationToken cancellationToken = default)
            {
                throw new NotSupportedException();
            }
        }

        private sealed class RecordingAdvertisingService : IAdvertisingService
        {
            private readonly TaskCompletionSource<bool> _started =
                new TaskCompletionSource<bool>(
                    TaskCreationOptions.RunContinuationsAsynchronously);

            public Func<CancellationToken, Task> Initialize { get; set; } =
                _ => Task.CompletedTask;

            public int InitializeCount { get; private set; }
            public Task Started => _started.Task;

            public AdvertisingServiceSnapshot Current =>
                throw new NotSupportedException();

            public event Action<AdvertisingServiceSnapshot> Changed
            {
                add { }
                remove { }
            }

            public event Action<AdvertisingShowResult> ShowCompleted
            {
                add { }
                remove { }
            }

            public event Action<AdvertisingImpression> ImpressionRecorded
            {
                add { }
                remove { }
            }

            public event Action<AdvertisingClick> ClickRecorded
            {
                add { }
                remove { }
            }

            public event Action<AdvertisingRevenue> RevenuePaid
            {
                add { }
                remove { }
            }

            public event Action<AdvertisingFailure> FailureReported
            {
                add { }
                remove { }
            }

            public Task InitializeAsync(
                CancellationToken cancellationToken = default)
            {
                InitializeCount++;
                _started.TrySetResult(true);
                return Initialize(cancellationToken);
            }

            public AdvertisingAccessDecision CanShow(string placementId)
            {
                throw new NotSupportedException();
            }

            public bool IsRemoved(string placementId)
            {
                throw new NotSupportedException();
            }

            public void SetRemoved(string placementId, bool removed)
            {
                throw new NotSupportedException();
            }

            public Task<AdvertisingOperationResult> PreloadAsync(
                string placementId,
                CancellationToken cancellationToken = default)
            {
                throw new NotSupportedException();
            }

            public Task<AdvertisingShowResult> ShowAsync(
                string placementId,
                CancellationToken cancellationToken = default)
            {
                throw new NotSupportedException();
            }

            public Task<AdvertisingOperationResult> ShowDisplayAsync(
                string placementId,
                CancellationToken cancellationToken = default)
            {
                throw new NotSupportedException();
            }

            public Task<AdvertisingOperationResult> SetDisplayVisibleAsync(
                string placementId,
                bool visible,
                CancellationToken cancellationToken = default)
            {
                throw new NotSupportedException();
            }

            public Task<AdvertisingOperationResult> UpdateNativeOverlayAsync(
                AdvertisingNativeOverlayRequest request,
                CancellationToken cancellationToken = default)
            {
                throw new NotSupportedException();
            }

            public Task<AdvertisingOperationResult> DestroyDisplayAsync(
                string placementId,
                CancellationToken cancellationToken = default)
            {
                throw new NotSupportedException();
            }
        }

        private sealed class RecordingIapService : IIAPService
        {
            private readonly TaskCompletionSource<bool> _started =
                new TaskCompletionSource<bool>(
                    TaskCreationOptions.RunContinuationsAsynchronously);

            public Func<CancellationToken, Task> Initialize { get; set; } =
                _ => Task.CompletedTask;

            public int InitializeCount { get; private set; }
            public int RetryCount { get; private set; }
            public Task Started => _started.Task;

            public IAPServiceSnapshot Current => throw new NotSupportedException();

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
                InitializeCount++;
                _started.TrySetResult(true);
                return Initialize(cancellationToken);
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
                RetryCount++;
                cancellationToken.ThrowIfCancellationRequested();
                return Task.CompletedTask;
            }
        }
    }
}
