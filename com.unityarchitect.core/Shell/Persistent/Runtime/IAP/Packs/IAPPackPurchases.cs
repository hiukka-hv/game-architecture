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
    /// balance at once when it does not. It returns when the purchase ends, without waiting for the flight. Use it
    /// for every pack bought from a screen, such as the Shop or an offer popup. Main thread only.
    /// </summary>
    public sealed class IAPPackPurchases
    {
        private readonly IIAPService _iap;
        private readonly IAPPackCatalog _catalog;
        private readonly IRewardPresentationService _presentation;
        private readonly IAPPackClaims _claims;
        private readonly RewardService _rewards;
        private readonly Func<string, string> _placementOf;

        /// <param name="presentation">Shows the rewards arriving; without it the purchase only updates the counters.
        /// </param>
        /// <param name="claims">Restored packs waiting to be claimed; buying one claims it instead.</param>
        /// <param name="rewards">Pays a claim; required with <paramref name="claims"/>.</param>
        /// <param name="placementOf">The resource_earn placement of a product, as for a purchase.</param>
        public IAPPackPurchases(IIAPService iap, IAPPackCatalog catalog, IRewardPresentationService presentation = null,
            IAPPackClaims claims = null, RewardService rewards = null, Func<string, string> placementOf = null)
        {
            _claims = rewards != null ? claims : null;
            _rewards = rewards;
            _placementOf = placementOf;
            _iap = iap ?? throw new ArgumentNullException(nameof(iap));
            _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
            _presentation = presentation;
        }

        /// <param name="origin">Where the rewards fly from, such as the buy button; null starts at the counters.</param>
        public async Task<IAPPurchaseResult> PurchaseAsync(string productId, RectTransform origin = null,
            CancellationToken cancellationToken = default)
        {
            IAPPack pack = _catalog.FindByProduct(productId);
            if (_claims != null && _claims.TryGetClaim(pack, out string claimed, out string orderId))
            {
                return await ClaimAsync(pack, claimed, orderId, origin, cancellationToken);
            }

            RewardReservation reservation = pack != null ? _presentation?.ReserveUpcoming(pack.ToItems()) : null;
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

            RewardFlight.Start(_presentation, new RewardPresentationRequest(reservation, origin), cancellationToken);
            return result;
        }

        // A restored pack is paid with its order's grant id, so it pays once; no store call and no iap_purchase.
        private async Task<IAPPurchaseResult> ClaimAsync(IAPPack pack, string productId, string orderId,
            RectTransform origin, CancellationToken cancellationToken)
        {
            RewardReservation reservation = _presentation?.ReserveUpcoming(pack.ToItems());
            var grant = new RewardGrant(IAPPackPurchaseProcessor.GrantPrefix + orderId, RewardSource.Purchase,
                pack.ToItems(), _placementOf?.Invoke(productId));
            bool granted;
            try
            {
                // The claim must be saved even if the screen closes meanwhile.
                granted = await _rewards.GrantAsync(grant, CancellationToken.None);
            }
            catch
            {
                reservation?.Dispose();
                throw;
            }

            _claims.Remove(productId);
            if (!granted || reservation == null)
            {
                reservation?.Dispose();
            }
            else
            {
                RewardFlight.Start(_presentation, new RewardPresentationRequest(reservation, origin), cancellationToken);
            }

            return new IAPPurchaseResult(IAPPurchaseStatus.Succeeded, productId, orderId, string.Empty,
                granted ? "Claimed." : "Already claimed.", isRestored: true);
        }
    }
}
