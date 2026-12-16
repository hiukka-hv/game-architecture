using System;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Game.Persistent;

namespace Game.Rewards
{
    /// <summary>
    /// The one way a screen pays a reward the player claims: an optional rewarded ad first, then the counters of
    /// the paid kinds hold their old number, the grant is saved whole through the <see cref="RewardService"/> and
    /// the rewards fly from the claim's origin. A failed save shows nothing and pays nothing. Main thread only.
    /// </summary>
    public sealed class RewardClaims
    {
        private readonly RewardService _rewards;
        private readonly IRewardPresentationService _presentation;
        private readonly GameRewardedAds _rewardedAds;

        /// <param name="presentation">Shows the rewards arriving; without it they are only saved.</param>
        /// <param name="rewardedAds">Plays the ad of a claim with a bonus; without it such a claim is declined.</param>
        public RewardClaims(RewardService rewards, IRewardPresentationService presentation = null,
            GameRewardedAds rewardedAds = null)
        {
            _rewards = rewards ?? throw new ArgumentNullException(nameof(rewards));
            _presentation = presentation;
            _rewardedAds = rewardedAds;
        }

        /// <summary>True when a claim with this grant id was already paid.</summary>
        public bool WasClaimed(string grantId) => !string.IsNullOrEmpty(grantId) && _rewards.WasGranted(grantId);

        public async Task<RewardClaimResult> ClaimAsync(RewardClaim claim, CancellationToken cancellationToken = default)
        {
            if (claim == null)
            {
                throw new ArgumentNullException(nameof(claim));
            }

            if (WasClaimed(claim.GrantId))
            {
                return new RewardClaimResult(RewardClaimOutcome.AlreadyClaimed);
            }

            if (claim.AdBonus != null && (_rewardedAds == null ||
                    !await _rewardedAds.ShowAsync(claim.AdBonus.PlacementId, claim.AdBonus.TrackingPlacement,
                        cancellationToken)))
            {
                return new RewardClaimResult(RewardClaimOutcome.Declined);
            }

            var grant = claim.GrantId == null
                ? RewardGrant.Once(claim.Source, claim.PaidItems, claim.Placement)
                : new RewardGrant(claim.GrantId, claim.Source, claim.PaidItems, claim.Placement);
            RewardReservation reservation = _presentation?.Reserve(grant.Items);
            try
            {
                // An earned ad must still pay when the screen closes: the save does not take the caller's token.
                if (!await _rewards.GrantAsync(grant, CancellationToken.None))
                {
                    reservation?.Dispose();
                    return new RewardClaimResult(RewardClaimOutcome.AlreadyClaimed);
                }
            }
            catch (Exception exception)
            {
                reservation?.Dispose();
                return new RewardClaimResult(RewardClaimOutcome.Failed, error: exception);
            }

            await PresentAsync(claim, reservation, cancellationToken);
            return new RewardClaimResult(
                claim.AdBonus == null ? RewardClaimOutcome.Claimed : RewardClaimOutcome.ClaimedWithBonus, grant.Items);
        }

        // Cancelling only stops the animation: the counters still end on the saved balance.
        private async Task PresentAsync(RewardClaim claim, RewardReservation reservation, CancellationToken token)
        {
            if (_presentation == null || reservation == null)
            {
                return;
            }

            try
            {
                await _presentation.PresentAsync(
                    new RewardPresentationRequest(reservation, claim.Origin, claim.StyleId, claim.Fly), token);
            }
            catch (OperationCanceledException)
            {
                reservation.Dispose();
            }
        }
    }
}
