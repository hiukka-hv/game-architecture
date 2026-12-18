using System.Collections.Generic;
using Game.Persistent.IAP;
using UnityArchitect.Systems.Analytics;
using UnityArchitect.Systems.IAP;

namespace Game.Tracking
{
    /// <summary>
    /// Tracks <c>iap_purchase</c> for every new successful purchase, with the store price, and the placement and
    /// show type of the click that started it (<see cref="IapPromotionTracking"/>). <c>currency</c> is sent only
    /// when the price is not in USD. Restored purchases are not revenue and are left out. With pack fulfillments it
    /// tracks when the pack is paid, so the event follows the reward even if the store's confirmation fails or comes
    /// late; without them it tracks the IAP service's successful purchases.
    /// </summary>
    internal sealed class IapTrackingObserver : TrackingObserver
    {
        public const string PurchaseEvent = "iap_purchase";

        private readonly IIAPService _iap;
        private readonly IAnalyticsService _analytics;
        private readonly IapPromotionTracking _promotions;
        private readonly IAPPackFulfillments _fulfillments;

        public IapTrackingObserver(IIAPService iap, IAnalyticsService analytics, IapPromotionTracking promotions = null,
            IAPPackFulfillments fulfillments = null)
        {
            _fulfillments = fulfillments;
            _promotions = promotions;
            _iap = iap ?? throw Missing(nameof(iap));
            _analytics = analytics ?? throw Missing(nameof(analytics));
        }

        protected override void Subscribe()
        {
            if (_fulfillments != null)
            {
                _fulfillments.Fulfilled += OnPurchaseCompleted;
            }
            else
            {
                _iap.PurchaseCompleted += OnPurchaseCompleted;
            }
        }

        protected override void Unsubscribe()
        {
            if (_fulfillments != null)
            {
                _fulfillments.Fulfilled -= OnPurchaseCompleted;
            }
            else
            {
                _iap.PurchaseCompleted -= OnPurchaseCompleted;
            }
        }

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
                ["order_id"] = AnalyticsValue.FromString(IAPStoreOrderIds.Fit(result.OrderId)),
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
