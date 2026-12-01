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
                ThrowIfDisposed();
                cancellationToken.ThrowIfCancellationRequested();
                if (_state == AdvertisingServiceState.Ready)
                {
                    return;
                }

                if (_initializationOwner == null)
                {
                    owner = new TaskCompletionSource<bool>(
                        TaskCreationOptions.RunContinuationsAsynchronously);
                    BeginWorkerLocked();
                    _initializationOwner = owner;
                    _state = AdvertisingServiceState.Initializing;
                    _lastError = string.Empty;
                    snapshot = CreateSnapshotLocked();
                }

                initialization = _initializationOwner.Task;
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
                _lifetimeToken.ThrowIfCancellationRequested();
                if (_consent != null)
                {
                    // Consent providers return early once initialized, even
                    // when that first attempt ended degraded (for example
                    // offline). A retry must refresh instead, so the provider
                    // re-reads its state; it never re-runs native SDK init.
                    AdvertisingConsentSnapshot previous = _consent.Current;
                    if (previous != null &&
                        previous.IsInitialized &&
                        !previous.CanInitializeAdvertising)
                    {
                        await _consent.RefreshAsync(_lifetimeToken)
                            .ConfigureAwait(false);
                    }
                    else
                    {
                        await _consent.InitializeAsync(_lifetimeToken)
                            .ConfigureAwait(false);
                    }
                    _lifetimeToken.ThrowIfCancellationRequested();
                    AdvertisingConsentSnapshot consentSnapshot =
                        _consent.Current;

                    lock (_sync)
                    {
                        ThrowIfDisposed();
                        _consentSnapshot = consentSnapshot;
                    }

                    if (consentSnapshot == null ||
                        !consentSnapshot.CanInitializeAdvertising)
                    {
                        throw new InvalidOperationException(
                            "Advertising cannot initialize until its " +
                            "Primary Consent Provider resolves consent. " +
                            (consentSnapshot?.LastError ??
                             "The provider returned no consent state."));
                    }
                }

                _lifetimeToken.ThrowIfCancellationRequested();
                await _gateway.InitializeAsync(
                        _placements,
                        _lifetimeToken)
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
                    UpdateOperationalStateLocked();
                    if (ReferenceEquals(_initializationOwner, owner))
                    {
                        _initializationOwner = null;
                    }
                    snapshot = CreateSnapshotLocked();
                    owner.TrySetResult(true);
                }
                NotifyChanged(snapshot);
                _ = ObserveFailureAsync(RunAutoPreloadAsync());
            }
            catch (OperationCanceledException)
            {
                AdvertisingServiceSnapshot snapshot;

                lock (_sync)
                {
                    if (ReferenceEquals(_initializationOwner, owner))
                    {
                        _initializationOwner = null;
                    }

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
                    if (ReferenceEquals(_initializationOwner, owner))
                    {
                        _initializationOwner = null;
                    }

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
            finally
            {
                EndWorker();
            }
        }

        private async Task RunAutoPreloadAsync()
        {
            for (int index = 0; index < _placements.Count; index++)
            {
                if (_lifetimeToken.IsCancellationRequested)
                {
                    return;
                }

                AdvertisingPlacementDefinition placement =
                    _placements[index];

                if (!placement.AutoPreload)
                {
                    continue;
                }

                try
                {
                    await PreloadAsync(placement.Id, _lifetimeToken)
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
