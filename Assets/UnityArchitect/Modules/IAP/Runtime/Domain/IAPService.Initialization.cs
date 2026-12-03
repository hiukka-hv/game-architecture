using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityArchitect.Systems.Logging;
using static UnityArchitect.Core.Async.TaskCancellation;

namespace UnityArchitect.Systems.IAP
{
    internal sealed partial class IAPService
    {
        public async Task InitializeAsync(CancellationToken cancellationToken = default)
        {
            Task initialization;
            TaskCompletionSource<bool> owner = null;
            IAPServiceSnapshot snapshot = null;
            CancellationToken lifetimeToken = default;

            lock (_sync)
            {
                if (_disposed)
                {
                    throw new ObjectDisposedException(nameof(IAPService));
                }

                cancellationToken.ThrowIfCancellationRequested();
                if (_state == IAPServiceState.Ready)
                {
                    return;
                }

                if (_initializationOwner == null)
                {
                    owner = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                    _initializationOwner = owner;
                    _state = IAPServiceState.Initializing;
                    _lastError = string.Empty;
                    snapshot = CreateSnapshotLocked();
                    lifetimeToken = BeginOperationLocked();
                }

                initialization = _initializationOwner.Task;
            }

            if (owner != null)
            {
                _ = ObserveFailureAsync(initialization);
                NotifyChanged(snapshot);
                _ = RunInitializationAsync(owner, lifetimeToken);
            }

            await WaitForCallerAsync(initialization, cancellationToken).ConfigureAwait(false);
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

        private async Task RunInitializationAsync(TaskCompletionSource<bool> owner, CancellationToken lifetimeToken)
        {
            try
            {
                if (IsDisposed())
                {
                    return;
                }

                lifetimeToken.ThrowIfCancellationRequested();
                await _store.InitializeAsync(_definitions, lifetimeToken).ConfigureAwait(false);

                if (IsDisposed())
                {
                    return;
                }

                CompleteInitialization(owner);
            }
            catch (Exception exception)
            {
                FailInitialization(owner, exception);
            }
            finally
            {
                EndOperation();
            }
        }

        private bool IsDisposed()
        {
            lock (_sync)
            {
                return _disposed;
            }
        }

        private void CompleteInitialization(TaskCompletionSource<bool> owner)
        {
            IReadOnlyList<IAPProductSnapshot> products = CopyProducts(_store.Products);
            IAPServiceState state = _store.IsDegraded ? IAPServiceState.Degraded : IAPServiceState.Ready;
            bool canPurchase = _store.CanPurchase;
            string lastError = _store.LastError ?? string.Empty;
            IAPServiceSnapshot snapshot;

            lock (_sync)
            {
                if (_disposed)
                {
                    return;
                }

                _products = products;
                _state = state;
                _canPurchase = canPurchase;
                _lastError = lastError;
                snapshot = CreateSnapshotLocked();
                _initializationOwner = null;
                owner.TrySetResult(true);
            }

            NotifyChanged(snapshot);
        }

        private void FailInitialization(TaskCompletionSource<bool> owner, Exception exception)
        {
            IAPServiceSnapshot snapshot;

            lock (_sync)
            {
                if (_disposed)
                {
                    // The store task may finish after Dispose has cancelled its waiting callers.
                    return;
                }

                bool cancelled = exception is OperationCanceledException;
                _state = IAPServiceState.Failed;
                _canPurchase = false;
                _lastError = cancelled ? "IAP initialization was cancelled." : exception.Message;
                snapshot = CreateSnapshotLocked();
                _initializationOwner = null;

                if (!cancelled)
                {
                    _log?.Error("IAP initialization failed.", exception);
                }

                if (cancelled)
                {
                    owner.TrySetCanceled();
                }
                else
                {
                    owner.TrySetException(exception);
                }
            }

            NotifyChanged(snapshot);
        }
    }
}
