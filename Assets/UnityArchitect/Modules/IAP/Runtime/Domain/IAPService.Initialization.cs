using System;
using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.IAP
{
    internal sealed partial class IAPService
    {
        public async Task InitializeAsync(
            CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();
            cancellationToken.ThrowIfCancellationRequested();

            Task initialization;
            TaskCompletionSource<bool> owner = null;
            IAPServiceSnapshot snapshot = null;

            lock (_sync)
            {
                if (_state == IAPServiceState.Ready)
                {
                    return;
                }

                if (_initializationTask == null)
                {
                    owner = new TaskCompletionSource<bool>(
                        TaskCreationOptions.RunContinuationsAsynchronously);
                    _initializationTask = owner.Task;
                    _state = IAPServiceState.Initializing;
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

            await WaitForCallerAsync(
                    initialization,
                    cancellationToken)
                .ConfigureAwait(false);
        }

        private static async Task ObserveFailureAsync(Task task)
        {
            try
            {
                await task.ConfigureAwait(false);
            }
            catch
            {
                // A caller may stop waiting while store initialization continues.
            }
        }

        private async Task RunInitializationAsync(
            TaskCompletionSource<bool> owner)
        {
            try
            {
                await _store.InitializeAsync(
                        _definitions,
                        _lifetime.Token)
                    .ConfigureAwait(false);

                IAPServiceSnapshot snapshot;

                lock (_sync)
                {
                    if (_disposed)
                    {
                        owner.TrySetCanceled();
                        return;
                    }

                    _products = CopyProducts(_store.Products);
                    _state = _store.IsDegraded
                        ? IAPServiceState.Degraded
                        : IAPServiceState.Ready;
                    _canPurchase = _store.CanPurchase;
                    _lastError = _store.LastError ?? string.Empty;
                    _initializationTask = null;
                    snapshot = CreateSnapshotLocked();
                }

                owner.TrySetResult(true);
                NotifyChanged(snapshot);
            }
            catch (OperationCanceledException)
            {
                IAPServiceSnapshot snapshot;

                lock (_sync)
                {
                    _initializationTask = null;

                    if (_disposed)
                    {
                        snapshot = CreateSnapshotLocked();
                    }
                    else
                    {
                        _state = IAPServiceState.Failed;
                        _canPurchase = false;
                        _lastError = "IAP initialization was cancelled.";
                        snapshot = CreateSnapshotLocked();
                    }
                }

                owner.TrySetCanceled();
                NotifyChanged(snapshot);
            }
            catch (Exception exception)
            {
                IAPServiceSnapshot snapshot;

                lock (_sync)
                {
                    _initializationTask = null;

                    if (!_disposed)
                    {
                        _state = IAPServiceState.Failed;
                        _canPurchase = false;
                        _lastError = exception.Message;
                    }

                    snapshot = CreateSnapshotLocked();
                }

                owner.TrySetException(exception);
                NotifyChanged(snapshot);
            }
        }
    }
}
