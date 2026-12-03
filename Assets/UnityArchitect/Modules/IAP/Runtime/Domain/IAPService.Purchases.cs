using System;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using UnityArchitect.Systems.Logging;
using static UnityArchitect.Core.Async.TaskCancellation;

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
                _log?.Warning($"IAP purchase request for '{productId}' failed.", exception);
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
            bool conflictDetected = false;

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
                    conflictDetected = true;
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

            if (conflictDetected)
            {
                _log?.Warning(IAPOrderIdentity.ConflictMessage);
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
