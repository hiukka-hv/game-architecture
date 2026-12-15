using System.Collections.Generic;
using UnityArchitect.Systems.Analytics;
using UnityArchitect.Systems.IAP;

namespace Game.Tracking
{
    /// <summary>
    /// Tracks <c>iap_purchase</c> for every new successful purchase, with the store price, and the placement and
    /// show type of the click that started it (<see cref="IapPromotionTracking"/>). <c>currency</c> is sent only
    /// when the price is not in USD. Restored purchases are not revenue and are left out.
    /// </summary>
    internal sealed class IapTrackingObserver : TrackingObserver
    {
        public const string PurchaseEvent = "iap_purchase";

        private readonly IIAPService _iap;
        private readonly IAnalyticsService _analytics;
        private readonly IapPromotionTracking _promotions;

        public IapTrackingObserver(IIAPService iap, IAnalyticsService analytics, IapPromotionTracking promotions = null)
        {
            _promotions = promotions;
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
            string placement = string.Empty, showType = string.Empty, packName = result.ProductId;
            _promotions?.TryTakeClick(result.ProductId, out placement, out showType, out packName);
            var parameters = new Dictionary<string, AnalyticsValue>
            {
                ["placement"] = AnalyticsValue.FromString(placement ?? string.Empty),
                ["show_type"] = AnalyticsValue.FromString(showType ?? string.Empty),
                ["pack_name"] = AnalyticsValue.FromString(string.IsNullOrEmpty(packName) ? result.ProductId : packName),
                ["price"] = AnalyticsValue.FromNumber(product == null ? 0d : (double)product.Price),
                ["order_id"] = AnalyticsValue.FromString(result.OrderId ?? string.Empty),
            };
            string currency = product?.CurrencyCode ?? string.Empty;
            if (!string.Equals(currency, "USD", System.StringComparison.OrdinalIgnoreCase))
            {
                parameters["currency"] = AnalyticsValue.FromString(currency);
            }

            _analytics.Track(PurchaseEvent, parameters);
        }
    }
}
