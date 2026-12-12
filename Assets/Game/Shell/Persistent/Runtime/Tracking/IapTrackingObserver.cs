using System.Collections.Generic;
using UnityArchitect.Systems.Analytics;
using UnityArchitect.Systems.IAP;

namespace Game.Tracking
{
    /// <summary>
    /// Tracks <c>iap_purchase</c> for every new successful purchase, with the store price of the pack. Restored
    /// purchases are not revenue and are left out.
    /// </summary>
    internal sealed class IapTrackingObserver : TrackingObserver
    {
        public const string PurchaseEvent = "iap_purchase";

        private readonly IIAPService _iap;
        private readonly IAnalyticsService _analytics;

        public IapTrackingObserver(IIAPService iap, IAnalyticsService analytics)
        {
            _iap = iap ?? throw Missing(nameof(iap));
            _analytics = analytics ?? throw Missing(nameof(analytics));
        }

        protected override void Subscribe() => _iap.PurchaseCompleted += OnPurchaseCompleted;

        protected override void Unsubscribe() => _iap.PurchaseCompleted -= OnPurchaseCompleted;

        private void OnPurchaseCompleted(IAPPurchaseResult result)
        {
            if (result == null || !result.Succeeded || result.IsRestored)
            {
                return;
            }

            IAPProductSnapshot product = null;
            _iap.Current?.TryGetProduct(result.ProductId, out product);
            _analytics.Track(PurchaseEvent, new Dictionary<string, AnalyticsValue>
            {
                ["pack_name"] = AnalyticsValue.FromString(result.ProductId),
                ["price"] = AnalyticsValue.FromNumber(product == null ? 0d : (double)product.Price),
                ["currency"] = AnalyticsValue.FromString(product?.CurrencyCode ?? string.Empty),
                ["order_id"] = AnalyticsValue.FromString(result.OrderId ?? string.Empty),
            });
        }
    }
}
