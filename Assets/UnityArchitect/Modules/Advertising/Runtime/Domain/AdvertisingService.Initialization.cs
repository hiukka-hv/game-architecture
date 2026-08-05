using System;
using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.Advertising
{
    internal sealed partial class AdvertisingService
    {
        public async Task InitializeAsync(
            CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();
            cancellationToken.ThrowIfCancellationRequested();

            Task initialization;
            TaskCompletionSource<bool> owner = null;
            AdvertisingServiceSnapshot snapshot = null;

            lock (_sync)
            {
                if (_state == AdvertisingServiceState.Ready)
                {
                    return;
                }

                if (_initializationTask == null)
                {
                    owner = new TaskCompletionSource<bool>(
                        TaskCreationOptions.RunContinuationsAsynchronously);
                    _initializationTask = owner.Task;
                    _state = AdvertisingServiceState.Initializing;
                    _lastError = string.Empty;
                    snapshot = CreateSnapshotLocked();
                }

                initialization = _initializationTask;
            }

            if (owner != null)
            {
                NotifyChanged(snapshot);
                _ = RunInitializationAsync(owner);
                _ = ObserveFailureAsync(initialization);
            }

            await WaitForCallerAsync(initialization, cancellationToken)
                .ConfigureAwait(false);
        }

        private async Task RunInitializationAsync(
            TaskCompletionSource<bool> owner)
        {
            try
            {
                await _gateway.InitializeAsync(
                        _placements,
                        _lifetime.Token)
                    .ConfigureAwait(false);

                AdvertisingServiceSnapshot snapshot;

                lock (_sync)
                {
                    if (_disposed)
                    {
                        owner.TrySetCanceled();
                        return;
                    }

                    _gatewaySnapshot = _gateway.Current
                        ?? AdvertisingGatewaySnapshot.Uninitialized();
                    _state = _gatewaySnapshot.IsInitialized &&
                             !_gatewaySnapshot.IsDegraded &&
                             _gatewaySnapshot.CanRequestAds
                        ? AdvertisingServiceState.Ready
                        : AdvertisingServiceState.Degraded;
                    _lastError = _gatewaySnapshot.LastError;
                    _initializationTask = null;
                    snapshot = CreateSnapshotLocked();
                }

                owner.TrySetResult(true);
                NotifyChanged(snapshot);
                _ = ObserveFailureAsync(RunAutoPreloadAsync());
            }
            catch (OperationCanceledException)
            {
                AdvertisingServiceSnapshot snapshot;

                lock (_sync)
                {
                    _initializationTask = null;

                    if (!_disposed)
                    {
                        _state = AdvertisingServiceState.Failed;
                        _lastError =
                            "Advertising initialization was cancelled.";
                    }

                    snapshot = CreateSnapshotLocked();
                }

                owner.TrySetCanceled();
                NotifyChanged(snapshot);
            }
            catch (Exception exception)
            {
                AdvertisingServiceSnapshot snapshot;

                lock (_sync)
                {
                    _initializationTask = null;

                    if (!_disposed)
                    {
                        _state = AdvertisingServiceState.Failed;
                        _lastError = exception.Message;
                    }

                    snapshot = CreateSnapshotLocked();
                }

                owner.TrySetException(exception);
                NotifyChanged(snapshot);
            }
        }

        private async Task RunAutoPreloadAsync()
        {
            for (int index = 0; index < _placements.Count; index++)
            {
                AdvertisingPlacementDefinition placement =
                    _placements[index];

                if (!placement.Enabled || !placement.AutoPreload)
                {
                    continue;
                }

                try
                {
                    await PreloadAsync(placement.Id, _lifetime.Token)
                        .ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    return;
                }
                catch
                {
                    // A placement can recover through a later explicit preload.
                }
            }
        }

        private static async Task ObserveFailureAsync(Task task)
        {
            try
            {
                await task.ConfigureAwait(false);
            }
            catch
            {
                // A caller may stop waiting while the owned operation continues.
            }
        }
    }
}
