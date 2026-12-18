using System.Text.RegularExpressions;
using UnityArchitect.Systems.IAP;

namespace Game.Persistent.IAP
{
    /// <summary>
    /// The order id people read in the store's console, for tracking: Google Play's <c>GPA.</c> order id from the
    /// receipt, else the store's order id. Unity IAP's Google order id is the purchase token, far longer than an
    /// analytics value may be. Stateless.
    /// </summary>
    public static class IAPStoreOrderIds
    {
        /// <summary>The longest order id tracking sends; longer ids are cut.</summary>
        public const int MaximumLength = 100;

        private static readonly Regex GooglePlayOrderId =
            new Regex(@"GPA\.\d{4}-\d{4}-\d{4}-\d{5}(\.\.\d+)?", RegexOptions.CultureInvariant);

        public static string TrackingIdOf(IAPPurchaseOrder order)
        {
            if (order == null)
            {
                return string.Empty;
            }

            Match google = string.IsNullOrEmpty(order.Receipt) ? Match.Empty : GooglePlayOrderId.Match(order.Receipt);
            return Fit(google.Success ? google.Value : order.OrderId);
        }

        /// <summary>Cuts an id to <see cref="MaximumLength"/>; null gives empty.</summary>
        public static string Fit(string orderId)
        {
            if (string.IsNullOrEmpty(orderId))
            {
                return string.Empty;
            }

            return orderId.Length <= MaximumLength ? orderId : orderId.Substring(0, MaximumLength);
        }
    }
}
