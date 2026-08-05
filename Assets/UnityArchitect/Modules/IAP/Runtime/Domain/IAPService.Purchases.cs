using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.IAP
{
    internal sealed partial class IAPService
    {
        public async Task<IAPPurchaseResult> PurchaseAsync(
            string productId,
            CancellationToken cancellationToken = default)
        {
            string normalized = IAPProductId.Require(productId);
            ThrowIfDisposed();
            cancellationToken.ThrowIfCancellationRequested();

            TaskCompletionSource<IAPPurchaseResult> completion;
            IAPPurchaseResult immediate = null;

            lock (_sync)
            {
                if (_state != IAPServiceState.Ready &&
                    _state != IAPServiceState.Degraded)
                {
                    immediate = new IAPPurchaseResult(
                        IAPPurchaseStatus.Unavailable,
                        normalized,
                        message: "IAP store is not ready.");
                    completion = null;
                }
                else if (!TryGetAvailableProductLocked(normalized))
                {
                    immediate = new IAPPurchaseResult(
                        IAPPurchaseStatus.Unavailable,
                        normalized,
                        message: "IAP product is unavailable.");
                    completion = null;
                }
                else if (_purchaseRequests.ContainsKey(normalized))
                {
                    immediate = new IAPPurchaseResult(
                        IAPPurchaseStatus.Failed,
                        normalized,
                        message:
                            "A purchase for this product is already active.");
                    completion = null;
                }
                else
                {
                    completion =
                        new TaskCompletionSource<IAPPurchaseResult>(
                            TaskCreationOptions.RunContinuationsAsynchronously);
                    _purchaseRequests.Add(normalized, completion);
                }
            }

            if (immediate != null)
            {
                NotifyPurchaseCompleted(immediate);
                return immediate;
            }

            _ = BeginPurchaseAsync(normalized, completion);

            return await WaitForCallerAsync(
                    completion.Task,
                    cancellationToken)
                .ConfigureAwait(false);
        }

        public async Task<IAPRestoreResult> RestoreAsync(
            CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();
            cancellationToken.ThrowIfCancellationRequested();

            lock (_sync)
            {
                if (_state != IAPServiceState.Ready &&
                    _state != IAPServiceState.Degraded)
                {
                    return new IAPRestoreResult(
                        false,
                        "IAP store is not initialized.");
                }
            }

            return await _store.RestoreAsync(cancellationToken)
                .ConfigureAwait(false);
        }

        public async Task RetryPendingAsync(
            CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();
            cancellationToken.ThrowIfCancellationRequested();

            IAPStoreOrder[] pending;

            lock (_sync)
            {
                pending = new IAPStoreOrder[_pendingOrders.Count];
                _pendingOrders.Values.CopyTo(pending, 0);
            }

            for (int index = 0; index < pending.Length; index++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                await StartOrderProcessing(
                        pending[index],
                        cancellationToken)
                    .ConfigureAwait(false);
            }
        }

        private async Task BeginPurchaseAsync(
            string productId,
            TaskCompletionSource<IAPPurchaseResult> completion)
        {
            try
            {
                await _store.PurchaseAsync(
                        productId,
                        _lifetime.Token)
                    .ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                CompletePurchaseRequest(
                    productId,
                    completion,
                    new IAPPurchaseResult(
                        IAPPurchaseStatus.Cancelled,
                        productId,
                        message: "Purchase operation was cancelled."));
            }
            catch (Exception exception)
            {
                CompletePurchaseRequest(
                    productId,
                    completion,
                    new IAPPurchaseResult(
                        IAPPurchaseStatus.Failed,
                        productId,
                        message: exception.Message));
            }
        }

        private void HandleOrderDiscovered(IAPStoreOrder order)
        {
            if (order == null)
            {
                return;
            }

            IAPServiceSnapshot snapshot;

            lock (_sync)
            {
                if (_disposed)
                {
                    return;
                }

                _pendingOrders[order.Token] = order;
                snapshot = CreateSnapshotLocked();
            }

            NotifyChanged(snapshot);
            _ = StartOrderProcessing(order, _lifetime.Token);
        }

        private void HandlePurchaseFailed(IAPStorePurchaseFailure failure)
        {
            if (failure == null)
            {
                return;
            }

            TaskCompletionSource<IAPPurchaseResult> completion;

            lock (_sync)
            {
                if (_disposed)
                {
                    return;
                }

                _purchaseRequests.TryGetValue(
                    failure.ProductId,
                    out completion);
            }

            IAPPurchaseResult result = new IAPPurchaseResult(
                failure.Status,
                failure.ProductId,
                message: failure.Message);

            if (completion != null)
            {
                CompletePurchaseRequest(
                    failure.ProductId,
                    completion,
                    result);
            }
            else
            {
                NotifyPurchaseCompleted(result);
            }
        }

        private Task StartOrderProcessing(
            IAPStoreOrder order,
            CancellationToken cancellationToken)
        {
            TaskCompletionSource<bool> owner;

            lock (_sync)
            {
                if (_processingOrders.TryGetValue(
                        order.Token,
                        out Task active))
                {
                    return active;
                }

                owner = new TaskCompletionSource<bool>(
                    TaskCreationOptions.RunContinuationsAsynchronously);
                _processingOrders.Add(order.Token, owner.Task);
            }

            _ = ProcessOrderAsync(order, cancellationToken, owner);
            return owner.Task;
        }

        private async Task ProcessOrderAsync(
            IAPStoreOrder storeOrder,
            CancellationToken cancellationToken,
            TaskCompletionSource<bool> owner)
        {
            IAPPurchaseStatus status = IAPPurchaseStatus.Deferred;
            string message = string.Empty;
            bool fulfilled = false;

            try
            {
                IAPPurchaseProcessingResult result =
                    await _processor.ProcessAsync(
                            storeOrder.Order,
                            cancellationToken)
                        .ConfigureAwait(false);

                if (result == null)
                {
                    throw new InvalidOperationException(
                        "IAP purchase processor returned no result.");
                }

                message = result.Message;

                switch (result.Decision)
                {
                    case IAPPurchaseProcessingDecision.Fulfilled:
                        if (storeOrder.Order.RequiresConfirmation)
                        {
                            await _store.ConfirmAsync(
                                    storeOrder.Token,
                                    cancellationToken)
                                .ConfigureAwait(false);
                        }

                        status = IAPPurchaseStatus.Succeeded;
                        fulfilled = true;
                        break;

                    case IAPPurchaseProcessingDecision.Rejected:
                        status = IAPPurchaseStatus.Failed;
                        break;

                    default:
                        status = IAPPurchaseStatus.Deferred;
                        break;
                }
            }
            catch (OperationCanceledException)
            {
                status = IAPPurchaseStatus.Deferred;
                message = "Purchase processing was cancelled and remains pending.";
            }
            catch (Exception exception)
            {
                status = IAPPurchaseStatus.Deferred;
                message = exception.Message;
            }

            IAPServiceSnapshot snapshot;
            bool disposed;

            lock (_sync)
            {
                _processingOrders.Remove(storeOrder.Token);
                disposed = _disposed;

                if (fulfilled && !disposed)
                {
                    _pendingOrders.Remove(storeOrder.Token);
                }

                snapshot = CreateSnapshotLocked();
            }

            if (!disposed)
            {
                CompleteOrderRequests(storeOrder.Order, status, message);
                NotifyChanged(snapshot);
            }

            owner.TrySetResult(true);
        }

        private void CompleteOrderRequests(
            IAPPurchaseOrder order,
            IAPPurchaseStatus status,
            string message)
        {
            for (int index = 0; index < order.ProductIds.Count; index++)
            {
                string productId = order.ProductIds[index];
                TaskCompletionSource<IAPPurchaseResult> completion;

                lock (_sync)
                {
                    _purchaseRequests.TryGetValue(
                        productId,
                        out completion);
                }

                IAPPurchaseResult result = new IAPPurchaseResult(
                    status,
                    productId,
                    order.OrderId,
                    order.TransactionId,
                    message,
                    order.IsRestored);

                if (completion != null)
                {
                    CompletePurchaseRequest(
                        productId,
                        completion,
                        result);
                }
                else
                {
                    NotifyPurchaseCompleted(result);
                }
            }
        }

        private void CompletePurchaseRequest(
            string productId,
            TaskCompletionSource<IAPPurchaseResult> completion,
            IAPPurchaseResult result)
        {
            bool ownsRequest = false;

            lock (_sync)
            {
                if (_purchaseRequests.TryGetValue(
                        productId,
                        out TaskCompletionSource<IAPPurchaseResult> active) &&
                    ReferenceEquals(active, completion))
                {
                    _purchaseRequests.Remove(productId);
                    ownsRequest = true;
                }
            }

            if (ownsRequest && completion.TrySetResult(result))
            {
                NotifyPurchaseCompleted(result);
            }
        }

        private bool TryGetAvailableProductLocked(string productId)
        {
            for (int index = 0; index < _products.Count; index++)
            {
                IAPProductSnapshot product = _products[index];

                if (string.Equals(
                        product.Id,
                        productId,
                        StringComparison.Ordinal) &&
                    product.Availability ==
                        IAPProductAvailability.Available)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
