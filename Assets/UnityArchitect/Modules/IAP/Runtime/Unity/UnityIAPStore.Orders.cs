using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using UnityEngine.Purchasing;
using UnityArchitect.Systems.IAP;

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
                completion?.TrySetResult(true);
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

            completion?.TrySetResult(true);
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
                IAPStoreOrder callback = CreateStoreOrder(order, false, false);
                string token = callback.Token;
                TaskCompletionSource<bool> completion = null;
                bool conflict;

                lock (_sync)
                {
                    if (_disposed)
                    {
                        return;
                    }

                    conflict = HasPendingIdentityConflictLocked(callback);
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
                            _confirmedUnityOrders.Add(token);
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
            catch (Exception exception)
            {
                FailConfirmationWaiters(exception);
                HandleCallbackFailure(
                    "Unity IAP returned an invalid confirmation",
                    exception);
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
                IAPStoreOrder callback = CreateStoreOrder(failed, false, false);
                string token = callback.Token;
                TaskCompletionSource<bool> confirmation = null;
                bool conflict;

                lock (_sync)
                {
                    if (_disposed)
                    {
                        return;
                    }

                    conflict = HasPendingIdentityConflictLocked(callback);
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
            catch (Exception exception)
            {
                FailConfirmationWaiters(exception);
                HandleCallbackFailure(
                    "Unity IAP returned an invalid failed order",
                    exception);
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

            IAPStoreOrder storeOrder = CreateStoreOrder(
                pending,
                isRestored,
                true);

            bool conflict;
            lock (_sync)
            {
                if (_disposed)
                {
                    return;
                }

                conflict = HasPendingIdentityConflictLocked(storeOrder);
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

            IAPStoreOrder storeOrder = CreateStoreOrder(order, isRestored, requiresConfirmation);
            bool conflict;
            lock (_sync)
            {
                if (_disposed)
                {
                    return;
                }

                conflict = HasPendingIdentityConflictLocked(storeOrder);
            }

            if (conflict)
            {
                MarkDegraded(IAPOrderIdentity.ConflictMessage);
                return;
            }

            InvokeSafely(OrderDiscovered, storeOrder);
        }

        private bool HasPendingIdentityConflictLocked(IAPStoreOrder incoming)
        {
            return _pendingUnityOrders.TryGetValue(incoming.Token, out var accepted) &&
                !IAPOrderIdentity.Matches(accepted.Snapshot.Order, incoming.Order);
        }

        private void PublishFailure(Order order, IAPPurchaseStatus status, string message, bool isHistorical = false)
        {
            IReadOnlyList<string> productIds = GetProductIds(order);
            string orderToken = order.Info?.TransactionID;
            bool isSingleProductOrder = productIds.Count == 1;

            for (int index = 0; index < productIds.Count; index++)
            {
                InvokeSafely(PurchaseFailed, new IAPStorePurchaseFailure(
                    productIds[index], status, message, orderToken, isHistorical, isSingleProductOrder));
            }
        }

        private IAPStoreOrder CreateStoreOrder(
            Order order,
            bool isRestored,
            bool requiresConfirmation)
        {
            IReadOnlyList<string> productIds = GetProductIds(order);
            string token = CreateOrderToken(order, productIds);
            string transactionId = order.Info?.TransactionID;
            string receipt = order.Info?.Receipt;
            string appleJws = order.Info?.Apple?.jwsRepresentation;

            return new IAPStoreOrder(
                token,
                new IAPPurchaseOrder(
                    token,
                    transactionId,
                    productIds,
                    UnityIAPServices.GetDefaultStore(),
                    receipt,
                    appleJws,
                    isRestored,
                    requiresConfirmation));
        }

        private static string CreateOrderToken(Order order)
        {
            return CreateOrderToken(order, GetProductIds(order));
        }

        private static string CreateOrderToken(
            Order order,
            IReadOnlyList<string> productIds)
        {
            string transactionId = order?.Info?.TransactionID;

            if (!string.IsNullOrWhiteSpace(transactionId))
            {
                return transactionId.Trim();
            }

            string originalTransactionId =
                order?.Info?.Apple?.OriginalTransactionID;

            if (!string.IsNullOrWhiteSpace(originalTransactionId))
            {
                return originalTransactionId.Trim();
            }

            string seed =
                UnityIAPServices.GetDefaultStore() + "|" +
                string.Join("|", productIds) + "|" +
                (order?.Info?.Receipt ?? string.Empty) + "|" +
                (order?.Info?.Apple?.jwsRepresentation ?? string.Empty);

            using (SHA256 sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(seed));
                StringBuilder text = new StringBuilder(hash.Length * 2);

                for (int index = 0; index < hash.Length; index++)
                {
                    text.Append(hash[index].ToString("x2"));
                }

                return "iap-" + text;
            }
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

        private void FailConfirmationWaiters(Exception exception)
        {
            TaskCompletionSource<bool>[] waiters;

            lock (_sync)
            {
                waiters = new TaskCompletionSource<bool>[
                    _confirmationWaiters.Count];
                _confirmationWaiters.Values.CopyTo(waiters, 0);
                _confirmationWaiters.Clear();
            }

            for (int index = 0; index < waiters.Length; index++)
            {
                waiters[index].TrySetException(
                    new InvalidOperationException(
                        "Unity IAP could not correlate a store confirmation.",
                        exception));
            }
        }
    }
}
