using System;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Systems.Advertising;
using UnityArchitect.Systems.Analytics;
using UnityArchitect.Systems.IAP;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.Privacy;

namespace Game.Flow
{
    internal sealed class OptionalServicesStartup : IApplicationShutdownHandler
    {
        private readonly ILogService _logging;
        private readonly ISharedServiceProvider _persistentServices;
        private readonly Func<CancellationToken, UniTask> _waitForFirstFrame;
        private readonly CancellationTokenSource _lifetimeSource =
            new CancellationTokenSource();
        private readonly object _lifecycleGate = new object();

        private Task _startupTask;
        private Task _shutdownTask;

        internal OptionalServicesStartup(
            ILogService logging,
            ISharedServiceProvider persistentServices,
            Func<CancellationToken, UniTask> waitForFirstFrame = null)
        {
            _logging = (logging ?? throw new ArgumentNullException(nameof(logging)))
                .For<OptionalServicesStartup>();
            _persistentServices = persistentServices ?? throw new ArgumentNullException(nameof(persistentServices));
            _waitForFirstFrame = waitForFirstFrame ?? (token => UniTask.NextFrame(token));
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

            ITrackingPermission trackingPermission = _persistentServices.GetService<ITrackingPermission>();
            if (trackingPermission != null)
            {
                await RequestTrackingPermissionAsync(trackingPermission, cancellationToken);
                if (cancellationToken.IsCancellationRequested)
                {
                    return;
                }
            }

            IAnalyticsService analytics = _persistentServices.GetService<IAnalyticsService>();
            IAdvertisingService advertising = _persistentServices.GetService<IAdvertisingService>();
            IIAPService iap = _persistentServices.GetService<IIAPService>();

            Task analyticsTask = analytics == null
                ? Task.CompletedTask
                : InitializeAnalyticsAsync(analytics, cancellationToken);
            Task advertisingTask = advertising == null
                ? Task.CompletedTask
                : InitializeAdvertisingAsync(advertising, cancellationToken);
            Task iapTask = iap == null
                ? Task.CompletedTask
                : InitializeIapAsync(iap, cancellationToken);

            await Task.WhenAll(
                analyticsTask,
                advertisingTask,
                iapTask);
        }

        private async Task RequestTrackingPermissionAsync(ITrackingPermission permission,
            CancellationToken cancellationToken)
        {
            try
            {
                await permission.RequestAsync(cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
            }
            catch (Exception exception)
            {
                _logging.Warning("Asking for the tracking permission failed.", exception);
            }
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
