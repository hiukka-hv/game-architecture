using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;

[assembly: InternalsVisibleTo("UnityArchitect.Platforms.Unity.IAP")]

namespace UnityArchitect.Systems.IAP
{
    internal sealed partial class IAPService
    {
        public async Task<IAPPurchaseResult> PurchaseAsync(string productId, CancellationToken cancellationToken = default)
        {
            string normalized = IAPProductId.Require(productId);
            TaskCompletionSource<IAPPurchaseResult> completion;
            IAPPurchaseResult immediate = null;
            CancellationToken lifetimeToken = default;

            lock (_sync)
            {
                ThrowIfDisposedLocked();
                cancellationToken.ThrowIfCancellationRequested();

                if (!_canPurchase)
                {
                    immediate = new IAPPurchaseResult(IAPPurchaseStatus.Unavailable, normalized, message: "IAP store is not ready.");
                    completion = null;
                }
                else if (!TryGetAvailableProductLocked(normalized))
                {
                    immediate = new IAPPurchaseResult(IAPPurchaseStatus.Unavailable, normalized, message: "IAP product is unavailable.");
                    completion = null;
                }
                else if (_purchaseRequests.ContainsKey(normalized))
                {
                    immediate = new IAPPurchaseResult(
                        IAPPurchaseStatus.Failed, normalized, message: "A purchase for this product is already active.");
                    completion = null;
                }
                else
                {
                    completion = new TaskCompletionSource<IAPPurchaseResult>(TaskCreationOptions.RunContinuationsAsynchronously);
                    _purchaseRequests.Add(normalized, completion);
                    lifetimeToken = BeginOperationLocked();
                }
            }

            if (immediate != null)
            {
                NotifyPurchaseCompleted(immediate);
                return immediate;
            }

            NotifyPurchaseStateChanged();
            _ = BeginPurchaseAsync(normalized, completion, lifetimeToken);

            return await WaitForPurchaseResultAsync(normalized, completion.Task, cancellationToken).ConfigureAwait(false);
        }

        private async Task<IAPPurchaseResult> WaitForPurchaseResultAsync(
            string productId, Task<IAPPurchaseResult> completion, CancellationToken cancellationToken)
        {
            if (!_purchaseWaitTimeout.HasValue || completion.IsCompleted)
            {
                return await WaitForCallerAsync(completion, cancellationToken).ConfigureAwait(false);
            }

            using var waiting = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            waiting.CancelAfter(_purchaseWaitTimeout.Value);

            try
            {
                return await WaitForCallerAsync(completion, waiting.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested && waiting.IsCancellationRequested)
            {
                if (completion.IsCompleted)
                {
                    return await completion.ConfigureAwait(false);
                }

                return new IAPPurchaseResult(
                    IAPPurchaseStatus.Deferred, productId, message: "Purchase result is still awaiting store or processing completion.");
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw new OperationCanceledException(cancellationToken);
            }
        }

        public async Task<IAPRestoreResult> RestoreAsync(CancellationToken cancellationToken = default)
        {
            CancellationToken lifetimeToken;
            lock (_sync)
            {
                ThrowIfDisposedLocked();
                cancellationToken.ThrowIfCancellationRequested();

                if (_state != IAPServiceState.Ready && _state != IAPServiceState.Degraded)
                {
                    return new IAPRestoreResult(false, "IAP store is not initialized.");
                }

                lifetimeToken = BeginOperationLocked();
            }

            try
            {
                using var linked = CancellationTokenSource.CreateLinkedTokenSource(lifetimeToken, cancellationToken);
                CancellationToken operationToken = linked.Token;
                operationToken.ThrowIfCancellationRequested();
                IAPRestoreResult result = await _store.RestoreAsync(operationToken).ConfigureAwait(false);
                operationToken.ThrowIfCancellationRequested();
                lifetimeToken.ThrowIfCancellationRequested();
                return result;
            }
            finally
            {
                EndOperation();
            }
        }

        public async Task RetryPendingAsync(CancellationToken cancellationToken = default)
        {
            string[] pending;
            lock (_sync)
            {
                ThrowIfDisposedLocked();
                cancellationToken.ThrowIfCancellationRequested();
                pending = new string[_pendingOrders.Count];
                _pendingOrders.Keys.CopyTo(pending, 0);
            }

            for (int index = 0; index < pending.Length; index++)
            {
                Task processing = StartOrderProcessing(pending[index], cancellationToken);
                await WaitForCallerAsync(processing, cancellationToken).ConfigureAwait(false);
            }
        }

        private async Task BeginPurchaseAsync(
            string productId, TaskCompletionSource<IAPPurchaseResult> completion, CancellationToken lifetimeToken)
        {
            try
            {
                lock (_sync)
                {
                    if (_disposed ||
                        !_purchaseRequests.TryGetValue(productId, out TaskCompletionSource<IAPPurchaseResult> active) ||
                        !ReferenceEquals(active, completion))
                    {
                        return;
                    }
                }

                lifetimeToken.ThrowIfCancellationRequested();
                await _store.PurchaseAsync(productId, lifetimeToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                CompletePurchaseRequest(
                    productId,
                    completion,
                    new IAPPurchaseResult(IAPPurchaseStatus.Cancelled, productId, message: "Purchase operation was cancelled."),
                    requireUnboundOrder: true);
            }
            catch (Exception exception)
            {
                CompletePurchaseRequest(
                    productId, completion,
                    new IAPPurchaseResult(IAPPurchaseStatus.Failed, productId, message: exception.Message),
                    requireUnboundOrder: true);
            }
            finally
            {
                EndOperation();
            }
        }

        private void HandleOrderDiscovered(IAPStoreOrder order)
        {
            if (order == null)
            {
                return;
            }

            IAPServiceSnapshot snapshot;
            TaskCompletionSource<bool> owner = null;
            CancellationToken lifetimeToken = default;
            IAPStoreOrder pending = null;

            lock (_sync)
            {
                if (_disposed)
                {
                    return;
                }

                if (!TryAcceptDiscoveredOrderLocked(order))
                {
                    if (_lastError == IAPOrderIdentity.ConflictMessage)
                    {
                        return;
                    }

                    _lastError = IAPOrderIdentity.ConflictMessage;
                }
                else
                {
                    ReserveOrderProcessingLocked(order.Token, out pending, out owner, out lifetimeToken);
                    if (owner == null)
                    {
                        return;
                    }
                }

                snapshot = CreateSnapshotLocked();
            }

            NotifyChanged(snapshot);
            if (owner != null)
            {
                _ = ProcessOrderAsync(pending, lifetimeToken, owner);
            }
        }

        private bool TryAcceptDiscoveredOrderLocked(IAPStoreOrder incoming)
        {
            bool processing = _processingOrders.ContainsKey(incoming.Token);
            if (_terminalOrders.TryGetValue(incoming.Token, out IAPPurchaseOrder terminal))
            {
                if (!IAPOrderIdentity.Matches(terminal, incoming.Order))
                {
                    return false;
                }

                if (!_pendingOrders.ContainsKey(incoming.Token) &&
                    (processing || (!incoming.Order.IsRestored && !incoming.Order.RequiresConfirmation)))
                {
                    // An equivalent terminal notification is not a new pending order.
                    return true;
                }
            }

            if (!_pendingOrders.TryGetValue(incoming.Token, out IAPStoreOrder accepted))
            {
                if (processing)
                {
                    return false;
                }

                CaptureOrderRequestLocked(incoming);
                _pendingOrders.Add(incoming.Token, incoming);
                return true;
            }

            if (!IAPOrderIdentity.Matches(accepted.Order, incoming.Order))
            {
                return false;
            }

            bool needsConfirmation = incoming.Order.RequiresConfirmation && !accepted.Order.RequiresConfirmation;
            if (processing && needsConfirmation)
            {
                return false;
            }

            // Compatible proof can be refreshed without changing an active worker's immutable payload.
            if (needsConfirmation ||
                (accepted.Order.RequiresConfirmation == incoming.Order.RequiresConfirmation &&
                 accepted.Order.IsRestored == incoming.Order.IsRestored))
            {
                _pendingOrders[incoming.Token] = incoming;
            }

            return true;
        }

        private void CaptureOrderRequestLocked(IAPStoreOrder storeOrder)
        {
            IAPPurchaseOrder order = storeOrder.Order;
            if (!_knownOrderTokens.Add(storeOrder.Token) || order.IsRestored || order.ProductIds.Count != 1)
            {
                return;
            }

            string productId = order.ProductIds[0];
            if (_purchaseRequests.TryGetValue(productId, out TaskCompletionSource<IAPPurchaseResult> owner) &&
                !_orderRequestOwners.ContainsValue(owner))
            {
                _orderRequestOwners.Add(storeOrder.Token, owner);
            }
        }

        private void HandlePurchaseFailed(IAPStorePurchaseFailure failure)
        {
            if (failure == null)
            {
                return;
            }

            var result = new IAPPurchaseResult(failure.Status, failure.ProductId, message: failure.Message);
            bool completed;
            lock (_sync)
            {
                if (_disposed)
                {
                    return;
                }

                TaskCompletionSource<IAPPurchaseResult> completion = FindFailureOwnerLocked(failure);
                completed = completion != null && TryCompletePurchaseRequestLocked(failure.ProductId, completion, result);
            }

            NotifyPurchaseCompleted(result);
            if (completed)
            {
                NotifyPurchaseStateChanged();
            }
        }

        private TaskCompletionSource<IAPPurchaseResult> FindFailureOwnerLocked(IAPStorePurchaseFailure failure)
        {
            bool hasToken = !string.IsNullOrEmpty(failure.OrderToken);
            bool knownToken = hasToken && !_knownOrderTokens.Add(failure.OrderToken);

            if (failure.IsHistorical || !failure.IsSingleProductOrder)
            {
                return null;
            }

            if (knownToken)
            {
                _orderRequestOwners.TryGetValue(failure.OrderToken, out TaskCompletionSource<IAPPurchaseResult> captured);
                return captured;
            }

            if (!_purchaseRequests.TryGetValue(failure.ProductId, out TaskCompletionSource<IAPPurchaseResult> active))
            {
                return null;
            }

            // Only an unbound request can accept a failure without a captured transaction owner.
            return _orderRequestOwners.ContainsValue(active) ? null : active;
        }

        private Task StartOrderProcessing(string token, CancellationToken cancellationToken)
        {
            Task processing;
            IAPStoreOrder order;
            TaskCompletionSource<bool> owner;
            CancellationToken lifetimeToken;

            lock (_sync)
            {
                cancellationToken.ThrowIfCancellationRequested();
                processing = ReserveOrderProcessingLocked(token, out order, out owner, out lifetimeToken);
            }

            if (owner != null)
            {
                _ = ProcessOrderAsync(order, lifetimeToken, owner);
            }

            return processing;
        }

        private Task ReserveOrderProcessingLocked(
            string token, out IAPStoreOrder order, out TaskCompletionSource<bool> owner, out CancellationToken lifetimeToken)
        {
            order = null;
            owner = null;
            lifetimeToken = default;

            if (_disposed)
            {
                return Task.CompletedTask;
            }

            if (_processingOrders.TryGetValue(token, out Task active))
            {
                return active;
            }

            if (!_pendingOrders.TryGetValue(token, out order))
            {
                return Task.CompletedTask;
            }

            owner = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            _processingOrders.Add(token, owner.Task);
            lifetimeToken = BeginOperationLocked();
            return owner.Task;
        }

        private async Task ProcessOrderAsync(IAPStoreOrder storeOrder, CancellationToken lifetimeToken, TaskCompletionSource<bool> owner)
        {
            try
            {
                IAPPurchaseStatus status = IAPPurchaseStatus.Deferred;
                string message = string.Empty;
                bool fulfilled = false;

                try
                {
                    bool awaitingConfirmation;
                    lock (_sync)
                    {
                        ThrowIfDisposedLocked();
                        awaitingConfirmation = _awaitingConfirmation.Contains(storeOrder.Token);
                    }

                    lifetimeToken.ThrowIfCancellationRequested();
                    if (!awaitingConfirmation)
                    {
                        IAPPurchaseProcessingResult result = await _processor.ProcessAsync(storeOrder.Order, lifetimeToken).ConfigureAwait(false);
                        if (result == null)
                        {
                            throw new InvalidOperationException("IAP purchase processor returned no result.");
                        }

                        message = result.Message;
                        if (result.Decision == IAPPurchaseProcessingDecision.Fulfilled)
                        {
                            lock (_sync)
                            {
                                ThrowIfDisposedLocked();
                                if (storeOrder.Order.RequiresConfirmation)
                                {
                                    _awaitingConfirmation.Add(storeOrder.Token);
                                }
                            }

                            awaitingConfirmation = storeOrder.Order.RequiresConfirmation;
                            fulfilled = !awaitingConfirmation;
                        }
                        else if (result.Decision == IAPPurchaseProcessingDecision.Rejected)
                        {
                            status = IAPPurchaseStatus.Failed;
                        }
                    }

                    if (awaitingConfirmation)
                    {
                        lock (_sync)
                        {
                            ThrowIfDisposedLocked();
                        }

                        lifetimeToken.ThrowIfCancellationRequested();
                        await _store.ConfirmAsync(storeOrder.Token, lifetimeToken).ConfigureAwait(false);
                        fulfilled = true;
                    }

                    if (fulfilled)
                    {
                        status = IAPPurchaseStatus.Succeeded;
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

                bool disposed;
                lock (_sync)
                {
                    disposed = _disposed;

                    if (fulfilled && !disposed)
                    {
                        _terminalOrders[storeOrder.Token] = IAPOrderIdentity.Capture(storeOrder.Order);
                        _awaitingConfirmation.Remove(storeOrder.Token);
                        _pendingOrders.Remove(storeOrder.Token);
                    }
                }

                if (!disposed)
                {
                    CompleteOrderRequests(storeOrder, status, message);
                    NotifyPurchaseStateChanged();
                }
            }
            finally
            {
                EndOperation();
                lock (_sync)
                {
                    _processingOrders.Remove(storeOrder.Token);
                    owner.TrySetResult(true);
                }
            }
        }

        private void CompleteOrderRequests(IAPStoreOrder storeOrder, IAPPurchaseStatus status, string message)
        {
            IAPPurchaseOrder order = storeOrder.Order;

            for (int index = 0; index < order.ProductIds.Count; index++)
            {
                string productId = order.ProductIds[index];
                var result = new IAPPurchaseResult(status, productId, order.OrderId, order.TransactionId, message, order.IsRestored);
                lock (_sync)
                {
                    if (_orderRequestOwners.TryGetValue(storeOrder.Token, out TaskCompletionSource<IAPPurchaseResult> completion))
                    {
                        if (!order.IsRestored && order.ProductIds.Count == 1)
                        {
                            TryCompletePurchaseRequestLocked(productId, completion, result);
                        }

                        _orderRequestOwners.Remove(storeOrder.Token);
                    }
                }

                NotifyPurchaseCompleted(result);
            }
        }

        private bool CompletePurchaseRequest(
            string productId, TaskCompletionSource<IAPPurchaseResult> completion, IAPPurchaseResult result, bool requireUnboundOrder = false)
        {
            lock (_sync)
            {
                if (requireUnboundOrder && _orderRequestOwners.ContainsValue(completion))
                {
                    return false;
                }

                if (!TryCompletePurchaseRequestLocked(productId, completion, result))
                {
                    return false;
                }
            }

            NotifyPurchaseCompleted(result);
            NotifyPurchaseStateChanged();
            return true;
        }

        private bool TryCompletePurchaseRequestLocked(
            string productId, TaskCompletionSource<IAPPurchaseResult> completion, IAPPurchaseResult result)
        {
            if (!_purchaseRequests.TryGetValue(productId, out TaskCompletionSource<IAPPurchaseResult> active) ||
                !ReferenceEquals(active, completion))
            {
                return false;
            }

            _purchaseRequests.Remove(productId);
            return completion.TrySetResult(result);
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

    internal static class IAPOrderIdentity
    {
        internal const string ConflictMessage = "IAP order identity conflicts or cannot be established; reconciliation is required.";

        internal static IAPPurchaseOrder Capture(IAPPurchaseOrder order)
        {
            return new IAPPurchaseOrder(order.OrderId, order.TransactionId, order.ProductIds, order.Platform,
                string.Empty, string.Empty, order.IsRestored, order.RequiresConfirmation);
        }

        internal static bool Matches(IAPPurchaseOrder accepted, IAPPurchaseOrder incoming)
        {
            if (ReferenceEquals(accepted, incoming))
            {
                return true;
            }

            if (string.IsNullOrWhiteSpace(accepted.TransactionId) || string.IsNullOrWhiteSpace(incoming.TransactionId) ||
                !string.Equals(accepted.TransactionId.Trim(), incoming.TransactionId.Trim(), StringComparison.Ordinal) ||
                !string.Equals(accepted.OrderId, incoming.OrderId, StringComparison.Ordinal) ||
                !string.Equals(accepted.Platform, incoming.Platform, StringComparison.Ordinal) ||
                accepted.ProductIds.Count != incoming.ProductIds.Count)
            {
                return false;
            }

            var products = new HashSet<string>(accepted.ProductIds, StringComparer.Ordinal);
            return products.SetEquals(incoming.ProductIds);
        }
    }
}
