using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace UnityArchitect.Systems.IAP
{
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
