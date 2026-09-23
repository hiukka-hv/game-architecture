using System;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using UnityArchitect.Core.Application;
using UnityArchitect.Systems.Advertising;
using UnityArchitect.Systems.Analytics;
using UnityArchitect.Systems.IAP;
using UnityArchitect.Systems.Logging;

namespace Game.Flow
{
    internal sealed class OptionalServicesStartup : IApplicationShutdownHandler
    {
        private readonly ILogService _logging;
        private readonly IAnalyticsService _analytics;
        private readonly IAdvertisingService _advertising;
        private readonly IIAPService _iap;
        private readonly Func<CancellationToken, UniTask> _waitForFirstFrame;
        private readonly CancellationTokenSource _lifetimeSource =
            new CancellationTokenSource();
        private readonly object _lifecycleGate = new object();

        private Task _startupTask;
        private Task _shutdownTask;

        public OptionalServicesStartup(ILogService logging)
            : this(
                logging,
                null,
                null,
                null,
                token => UniTask.NextFrame(token))
        {
        }

        internal OptionalServicesStartup(
            ILogService logging,
            IAnalyticsService analytics,
            IAdvertisingService advertising,
            IIAPService iap)
            : this(
                logging,
                analytics,
                advertising,
                iap,
                token => UniTask.NextFrame(token))
        {
        }

        internal OptionalServicesStartup(
            ILogService logging,
            IAnalyticsService analytics,
            IAdvertisingService advertising,
            IIAPService iap,
            Func<CancellationToken, UniTask> waitForFirstFrame)
        {
            _logging = (logging ?? throw new ArgumentNullException(nameof(logging)))
                .For<OptionalServicesStartup>();
            _analytics = analytics;
            _advertising = advertising;
            _iap = iap;
            _waitForFirstFrame = waitForFirstFrame ??
                throw new ArgumentNullException(nameof(waitForFirstFrame));
        }

        public void Start(CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            lock (_lifecycleGate)
            {
                if (_shutdownTask != null)
                {
                    throw new ObjectDisposedException(nameof(OptionalServicesStartup));
                }

                if (_startupTask != null)
                {
                    return;
                }

                // The route has committed, but its first frame must render before
                // provider initialization can do synchronous main-thread work.
                _startupTask = RunAsync(_lifetimeSource.Token);
            }
        }

        public Task ShutdownAsync(CancellationToken cancellationToken = default)
        {
            TaskCompletionSource<bool> completion = null;
            Task shutdownTask;

            lock (_lifecycleGate)
            {
                if (_shutdownTask == null)
                {
                    completion = new TaskCompletionSource<bool>(
                        TaskCreationOptions.RunContinuationsAsynchronously);
                    _shutdownTask = completion.Task;
                }

                shutdownTask = _shutdownTask;
            }

            if (completion != null)
            {
                // Owned cleanup is not canceled by an individual caller.
                _ = CompleteShutdownAsync(completion);
            }

            return shutdownTask;
        }

        private async Task RunAsync(CancellationToken cancellationToken)
        {
            try
            {
                await _waitForFirstFrame(cancellationToken);
            }
            catch (OperationCanceledException)
                when (cancellationToken.IsCancellationRequested)
            {
                return;
            }

            Task analyticsTask = _analytics == null
                ? Task.CompletedTask
                : InitializeAnalyticsAsync(_analytics, cancellationToken);
            Task advertisingTask = _advertising == null
                ? Task.CompletedTask
                : InitializeAdvertisingAsync(_advertising, cancellationToken);
            Task iapTask = _iap == null
                ? Task.CompletedTask
                : InitializeIapAsync(_iap, cancellationToken);

            await Task.WhenAll(
                analyticsTask,
                advertisingTask,
                iapTask);
        }

        private async Task InitializeAnalyticsAsync(
            IAnalyticsService service,
            CancellationToken cancellationToken)
        {
            try
            {
                await service.InitializeAsync(cancellationToken);
            }
            catch (OperationCanceledException)
                when (cancellationToken.IsCancellationRequested)
            {
            }
            catch (Exception exception)
            {
                _logging.Warning(
                    "Optional Analytics initialization failed.",
                    exception);
            }
        }

        private async Task InitializeAdvertisingAsync(
            IAdvertisingService service,
            CancellationToken cancellationToken)
        {
            try
            {
                await service.InitializeAsync(cancellationToken);
            }
            catch (OperationCanceledException)
                when (cancellationToken.IsCancellationRequested)
            {
            }
            catch (Exception exception)
            {
                _logging.Warning(
                    "Optional Advertising initialization failed.",
                    exception);
            }
        }

        private async Task InitializeIapAsync(
            IIAPService service,
            CancellationToken cancellationToken)
        {
            try
            {
                await service.InitializeAsync(cancellationToken);
                cancellationToken.ThrowIfCancellationRequested();
                await service.RetryPendingAsync(cancellationToken);
            }
            catch (OperationCanceledException)
                when (cancellationToken.IsCancellationRequested)
            {
            }
            catch (Exception exception)
            {
                _logging.Warning(
                    "Optional IAP initialization or purchase recovery failed.",
                    exception);
            }
        }

        private async Task CompleteShutdownAsync(
            TaskCompletionSource<bool> completion)
        {
            Exception cancellationFailure = null;
            Exception startupFailure = null;
            Task startupTask;

            lock (_lifecycleGate)
            {
                startupTask = _startupTask;
            }

            try
            {
                _lifetimeSource.Cancel();
            }
            catch (Exception exception)
            {
                cancellationFailure = exception;
            }

            try
            {
                if (startupTask != null)
                {
                    await startupTask;
                }
            }
            catch (Exception exception)
            {
                startupFailure = exception;
            }
            finally
            {
                _lifetimeSource.Dispose();
            }

            if (cancellationFailure != null || startupFailure != null)
            {
                Exception failure = cancellationFailure != null &&
                    startupFailure != null
                    ? new AggregateException(
                        "Optional service startup could not shut down cleanly.",
                        cancellationFailure,
                        startupFailure)
                    : cancellationFailure ?? startupFailure;
                completion.TrySetException(failure);
                return;
            }

            completion.TrySetResult(true);
        }
    }
}
