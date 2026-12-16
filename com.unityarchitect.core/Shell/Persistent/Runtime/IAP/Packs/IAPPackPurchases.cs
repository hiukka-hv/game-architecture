using System;
using System.Threading;
using System.Threading.Tasks;
using Game.Rewards;
using UnityArchitect.Systems.IAP;
using UnityEngine;

namespace Game.Persistent.IAP
{
    /// <summary>
    /// Buys a pack from a screen and shows its rewards flying from the buy button: the counters of the pack's kinds
    /// hold their old number during the purchase, the rewards fly in when it succeeds and the counters show the real
    /// balance at once when it does not. Use it for every pack bought from a screen, such as the Shop or an offer
    /// popup. Main thread only.
    /// </summary>
    public sealed class IAPPackPurchases
    {
        private readonly IIAPService _iap;
        private readonly IAPPackCatalog _catalog;
        private readonly IRewardPresentationService _presentation;

        /// <param name="presentation">Shows the rewards arriving; without it the purchase only updates the counters.</param>
        public IAPPackPurchases(IIAPService iap, IAPPackCatalog catalog, IRewardPresentationService presentation = null)
        {
            _iap = iap ?? throw new ArgumentNullException(nameof(iap));
            _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
            _presentation = presentation;
        }

        /// <param name="origin">Where the rewards fly from, such as the buy button; null starts at the counters.</param>
        public async Task<IAPPurchaseResult> PurchaseAsync(string productId, RectTransform origin = null,
            CancellationToken cancellationToken = default)
        {
            IAPPack pack = _catalog.FindByProduct(productId);
            RewardReservation reservation = pack != null ? _presentation?.Reserve(pack.ToItems()) : null;
            IAPPurchaseResult result;
            try
            {
                result = await _iap.PurchaseAsync(productId, cancellationToken);
            }
            catch
            {
                reservation?.Dispose();
                throw;
            }

            if (reservation == null)
            {
                return result;
            }

            if (result.Status != IAPPurchaseStatus.Succeeded)
            {
                reservation.Dispose();
                return result;
            }

            try
            {
                await _presentation.PresentAsync(new RewardPresentationRequest(reservation, origin), cancellationToken);
            }
            catch (OperationCanceledException)
            {
                reservation.Dispose();
            }

            return result;
        }
    }
}
