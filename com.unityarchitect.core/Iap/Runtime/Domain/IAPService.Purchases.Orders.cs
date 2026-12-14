using System;
using System.Threading;
using System.Threading.Tasks;
using UnityArchitect.Systems.Logging;
using static UnityArchitect.Core.Async.TaskCancellation;

namespace UnityArchitect.Systems.IAP
{
    // Order processing: reserves one processing task per order and settles waiting purchase requests.
    internal sealed partial class IAPService
    {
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
                IAPOrderOutcome outcome = await RunOrderAsync(storeOrder, lifetimeToken).ConfigureAwait(false);
                bool disposed;

                lock (_sync)
                {
                    disposed = _disposed;

                    if (outcome.Fulfilled && !disposed)
                    {
                        _terminalOrders[storeOrder.Token] = IAPOrderIdentity.Capture(storeOrder.Order);
                        _awaitingConfirmation.Remove(storeOrder.Token);
                        _pendingOrders.Remove(storeOrder.Token);
                    }
                }

                if (!disposed)
                {
                    CompleteOrderRequests(storeOrder, outcome.Status, outcome.Message);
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

        /// <summary>
        /// Processes the order and confirms it with the store. Failures leave the order pending (Deferred) so
        /// a later retry can finish it; only a rejection is reported as Failed.
        /// </summary>
        private async Task<IAPOrderOutcome> RunOrderAsync(IAPStoreOrder storeOrder, CancellationToken lifetimeToken)
        {
            var outcome = new IAPOrderOutcome(IAPPurchaseStatus.Deferred, string.Empty, false);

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
                    outcome = await ProcessWithProcessorAsync(storeOrder, lifetimeToken).ConfigureAwait(false);
                    awaitingConfirmation = outcome.AwaitingConfirmation;
                }

                if (awaitingConfirmation)
                {
                    lock (_sync)
                    {
                        ThrowIfDisposedLocked();
                    }

                    lifetimeToken.ThrowIfCancellationRequested();
                    await _store.ConfirmAsync(storeOrder.Token, lifetimeToken).ConfigureAwait(false);
                    outcome = outcome.Confirmed();
                }

                return outcome;
            }
            catch (OperationCanceledException)
            {
                return new IAPOrderOutcome(
                    IAPPurchaseStatus.Deferred,
                    "Purchase processing was cancelled and remains pending.",
                    false);
            }
            catch (Exception exception)
            {
                _log?.Warning("IAP order processing failed; the order stays pending for a retry.", exception);
                return new IAPOrderOutcome(IAPPurchaseStatus.Deferred, exception.Message, false);
            }
        }

        private async Task<IAPOrderOutcome> ProcessWithProcessorAsync(IAPStoreOrder storeOrder, CancellationToken lifetimeToken)
        {
            IAPPurchaseProcessingResult result = await _processor.ProcessAsync(storeOrder.Order, lifetimeToken).ConfigureAwait(false);

            if (result == null)
            {
                throw new InvalidOperationException("IAP purchase processor returned no result.");
            }

            if (result.Decision == IAPPurchaseProcessingDecision.Rejected)
            {
                _log?.Warning($"IAP purchase processor rejected an order: {result.Message}");
                return new IAPOrderOutcome(IAPPurchaseStatus.Failed, result.Message, false);
            }

            if (result.Decision != IAPPurchaseProcessingDecision.Fulfilled)
            {
                return new IAPOrderOutcome(IAPPurchaseStatus.Deferred, result.Message, false);
            }

            bool requiresConfirmation = storeOrder.Order.RequiresConfirmation;

            lock (_sync)
            {
                ThrowIfDisposedLocked();

                if (requiresConfirmation)
                {
                    _awaitingConfirmation.Add(storeOrder.Token);
                }
            }

            return requiresConfirmation
                ? IAPOrderOutcome.NeedsConfirmation(result.Message)
                : new IAPOrderOutcome(IAPPurchaseStatus.Succeeded, result.Message, true);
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
    }
}
