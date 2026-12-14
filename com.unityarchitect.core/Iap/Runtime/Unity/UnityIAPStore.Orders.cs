using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine.Purchasing;
using UnityArchitect.Systems.IAP;
using static UnityArchitect.Core.Async.SafeEventInvoker;

namespace UnityArchitect.Platforms.Unity.IAP
{
    internal sealed partial class UnityIAPStore
    {
        private void HandlePurchasesFetched(Orders orders)
        {
            TaskCompletionSource<bool> completion;

            lock (_sync)
            {
                if (_disposed)
                {
                    return;
                }

                completion = _purchaseFetch;
            }

            try
            {
                if (orders != null)
                {
                    for (int index = 0;
                         index < orders.ConfirmedOrders.Count;
                         index++)
                    {
                        PublishOrder(
                            orders.ConfirmedOrders[index],
                            true,
                            false);
                    }

                    for (int index = 0;
                         index < orders.DeferredOrders.Count;
                         index++)
                    {
                        PublishFailure(
                            orders.DeferredOrders[index],
                            IAPPurchaseStatus.Deferred,
                            "Purchase is awaiting store or parental approval.",
                            isHistorical: true);
                    }
                }
            }
            catch (Exception exception)
            {
                HandleCallbackFailure(
                    "Unity IAP returned invalid existing purchase data",
                    exception);
            }
            finally
            {
                CompleteFetch(false, completion);
            }
        }

        private void HandlePurchasesFetchFailed(
            PurchasesFetchFailureDescription failure)
        {
            string message = string.IsNullOrWhiteSpace(failure?.Message)
                ? "Unity IAP failed to fetch existing purchases."
                : failure.Message;
            TaskCompletionSource<bool> completion;

            lock (_sync)
            {
                if (_disposed)
                {
                    return;
                }

                _degraded = true;
                _lastError = message;
                completion = _purchaseFetch;
            }

            CompleteFetch(false, completion);
            InvokeSafely(Disconnected, message);
        }

        private void HandlePurchasePending(PendingOrder order)
        {
            try
            {
                PublishPendingOrder(order, false);
            }
            catch (Exception exception)
            {
                HandleCallbackFailure(
                    "Unity IAP returned an invalid pending order",
                    exception);
            }
        }

        private void HandlePurchaseConfirmed(Order order)
        {
            if (order == null)
            {
                return;
            }

            try
            {
                if (!TryCreateStoreOrder(order, false, false, out IAPStoreOrder callback))
                {
                    MarkDegraded(UnityIAPTransactionIdentity.UnresolvedMessage);
                    return;
                }

                string token = callback.Token;
                TaskCompletionSource<bool> completion = null;
                bool conflict;

                lock (_sync)
                {
                    if (_disposed)
                    {
                        return;
                    }

                    if (!_pendingUnityOrders.ContainsKey(token))
                    {
                        return;
                    }

                    conflict = HasOwnedIdentityConflictLocked(callback);
                    if (!conflict)
                    {
                        _confirmationWaiters.TryGetValue(token, out completion);
                        if (completion != null)
                        {
                            _confirmationWaiters.Remove(token);
                        }

                        if (order is ConfirmedOrder)
                        {
                            _pendingUnityOrders.Remove(token);
                            _confirmedUnityOrders[token] = IAPOrderIdentity.Capture(callback.Order);
                        }
                    }
                }

                if (conflict)
                {
                    MarkDegraded(IAPOrderIdentity.ConflictMessage);
                    return;
                }

                if (completion == null)
                {
                    return;
                }

                if (order is FailedOrder failed)
                {
                    completion.TrySetException(
                        new InvalidOperationException(
                            string.IsNullOrWhiteSpace(failed.Details)
                                ? failed.FailureReason.ToString()
                                : failed.Details));
                }
                else if (order is ConfirmedOrder)
                {
                    completion.TrySetResult(true);
                }
                else
                {
                    completion.TrySetException(
                        new InvalidOperationException(
                            $"Unity IAP returned unsupported confirmation " +
                            $"type '{order.GetType().Name}'."));
                }
            }
            catch (Exception)
            {
                MarkDegraded("Unity IAP returned an invalid confirmation; reconciliation is required.");
            }
        }

        private void HandleUnityPurchaseFailed(FailedOrder failed)
        {
            if (failed == null)
            {
                return;
            }

            try
            {
                if (!TryCreateStoreOrder(failed, false, false, out IAPStoreOrder callback))
                {
                    PublishFailure(failed, MapFailureStatus(failed.FailureReason),
                        string.IsNullOrWhiteSpace(failed.Details) ? failed.FailureReason.ToString() : failed.Details);
                    return;
                }

                string token = callback.Token;
                TaskCompletionSource<bool> confirmation = null;
                bool conflict;

                lock (_sync)
                {
                    if (_disposed)
                    {
                        return;
                    }

                    conflict = HasOwnedIdentityConflictLocked(callback);
                    if (!conflict && _confirmationWaiters.TryGetValue(token, out confirmation))
                    {
                        _confirmationWaiters.Remove(token);
                    }
                }

                if (conflict)
                {
                    MarkDegraded(IAPOrderIdentity.ConflictMessage);
                    return;
                }

                if (confirmation != null)
                {
                    confirmation.TrySetException(
                        new InvalidOperationException(
                            string.IsNullOrWhiteSpace(failed.Details)
                                ? failed.FailureReason.ToString()
                                : failed.Details));
                    return;
                }

                PublishFailure(
                    failed,
                    MapFailureStatus(failed.FailureReason),
                    string.IsNullOrWhiteSpace(failed.Details)
                        ? failed.FailureReason.ToString()
                        : failed.Details);
            }
            catch (Exception)
            {
                MarkDegraded("Unity IAP returned an invalid failed order; reconciliation is required.");
            }
        }

        private void HandlePurchaseDeferred(DeferredOrder deferred)
        {
            try
            {
                PublishFailure(
                    deferred,
                    IAPPurchaseStatus.Deferred,
                    "Purchase is awaiting store or parental approval.");
            }
            catch (Exception exception)
            {
                HandleCallbackFailure(
                    "Unity IAP returned an invalid deferred order",
                    exception);
            }
        }

        private void PublishPendingOrder(
            PendingOrder pending,
            bool isRestored)
        {
            if (pending == null)
            {
                return;
            }

            if (!TryCreateStoreOrder(pending, isRestored, true, out IAPStoreOrder storeOrder))
            {
                MarkDegraded(UnityIAPTransactionIdentity.UnresolvedMessage);
                return;
            }

            bool conflict;
            lock (_sync)
            {
                if (_disposed)
                {
                    return;
                }

                conflict = HasOwnedIdentityConflictLocked(storeOrder);
                if (!conflict && !_pendingUnityOrders.ContainsKey(storeOrder.Token))
                {
                    _pendingUnityOrders.Add(storeOrder.Token, (pending, storeOrder));
                }
            }

            if (conflict)
            {
                MarkDegraded(IAPOrderIdentity.ConflictMessage);
                return;
            }

            InvokeSafely(OrderDiscovered, storeOrder);
        }

        private void PublishOrder(
            Order order,
            bool isRestored,
            bool requiresConfirmation)
        {
            if (order == null)
            {
                return;
            }

            if (!TryCreateStoreOrder(order, isRestored, requiresConfirmation, out IAPStoreOrder storeOrder))
            {
                MarkDegraded(UnityIAPTransactionIdentity.UnresolvedMessage);
                return;
            }

            bool conflict;
            lock (_sync)
            {
                if (_disposed)
                {
                    return;
                }

                conflict = HasOwnedIdentityConflictLocked(storeOrder);
            }

            if (conflict)
            {
                MarkDegraded(IAPOrderIdentity.ConflictMessage);
                return;
            }

            InvokeSafely(OrderDiscovered, storeOrder);
        }

        private bool HasOwnedIdentityConflictLocked(IAPStoreOrder incoming)
        {
            return (_pendingUnityOrders.TryGetValue(incoming.Token, out var accepted) &&
                    !IAPOrderIdentity.Matches(accepted.Snapshot.Order, incoming.Order)) ||
                (_confirmedUnityOrders.TryGetValue(incoming.Token, out IAPPurchaseOrder confirmed) &&
                    !IAPOrderIdentity.Matches(confirmed, incoming.Order));
        }

        private void PublishFailure(Order order, IAPPurchaseStatus status, string message, bool isHistorical = false)
        {
            IReadOnlyList<string> productIds = GetProductIds(order);
            bool resolved = UnityIAPTransactionIdentity.TryResolve(order.Info?.TransactionID, out string orderToken);
            bool conflict = false;
            IAPStoreOrder snapshot = resolved ? CreateStoreOrder(order, productIds, orderToken, false, false) : null;

            lock (_sync)
            {
                if (_disposed)
                {
                    return;
                }

                if (resolved)
                {
                    conflict = HasOwnedIdentityConflictLocked(snapshot);
                }
            }

            if (conflict)
            {
                MarkDegraded(IAPOrderIdentity.ConflictMessage);
                return;
            }

            bool isSingleProductOrder = productIds.Count == 1;
            for (int index = 0; index < productIds.Count; index++)
            {
                InvokeSafely(PurchaseFailed, new IAPStorePurchaseFailure(
                    productIds[index], status, message, orderToken, isHistorical, isSingleProductOrder));
            }
        }

        private static bool TryCreateStoreOrder(Order order, bool isRestored, bool requiresConfirmation, out IAPStoreOrder storeOrder)
        {
            storeOrder = null;
            if (!UnityIAPTransactionIdentity.TryResolve(order?.Info?.TransactionID, out string token))
            {
                return false;
            }

            storeOrder = CreateStoreOrder(order, GetProductIds(order), token, isRestored, requiresConfirmation);
            return true;
        }

        private static IAPStoreOrder CreateStoreOrder(
            Order order,
            IReadOnlyList<string> productIds,
            string token,
            bool isRestored,
            bool requiresConfirmation)
        {
            return new IAPStoreOrder(token, new IAPPurchaseOrder(
                token, order.Info?.TransactionID, productIds, UnityIAPServices.GetDefaultStore(),
                order.Info?.Receipt, order.Info?.Apple?.jwsRepresentation, isRestored, requiresConfirmation));
        }

        private static IReadOnlyList<string> GetProductIds(Order order)
        {
            IReadOnlyList<CartItem> items = order?.CartOrdered?.Items();

            if (items == null || items.Count == 0)
            {
                throw new InvalidOperationException(
                    "Unity IAP order contains no products.");
            }

            List<string> ids = new List<string>(items.Count);
            HashSet<string> unique =
                new HashSet<string>(StringComparer.Ordinal);

            for (int index = 0; index < items.Count; index++)
            {
                string id = items[index]?.Product?.uSku;

                if (!string.IsNullOrWhiteSpace(id) && unique.Add(id))
                {
                    ids.Add(id);
                }
            }

            if (ids.Count == 0)
            {
                throw new InvalidOperationException(
                    "Unity IAP order contains no recognized product ids.");
            }

            return ids.AsReadOnly();
        }

        private static IAPPurchaseStatus MapFailureStatus(
            PurchaseFailureReason reason)
        {
            switch (reason)
            {
                case PurchaseFailureReason.UserCancelled:
                case PurchaseFailureReason.OrderCancelled:
                    return IAPPurchaseStatus.Cancelled;

                case PurchaseFailureReason.PurchasingUnavailable:
                case PurchaseFailureReason.ProductUnavailable:
                case PurchaseFailureReason.StoreNotConnected:
                case PurchaseFailureReason.NotSupported:
                    return IAPPurchaseStatus.Unavailable;

                default:
                    return IAPPurchaseStatus.Failed;
            }
        }
    }
}
