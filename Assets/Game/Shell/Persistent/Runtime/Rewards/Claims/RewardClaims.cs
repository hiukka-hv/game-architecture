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
    /// the rewards fly from the claim's origin. Callers can wait for the flight before closing their screen.
    /// A failed save shows nothing and pays nothing. Main thread only.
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

        /// <summary>Returns once the reward is saved, while the flight plays on.</summary>
        public Task<RewardClaimResult> ClaimAsync(RewardClaim claim, CancellationToken cancellationToken = default) =>
            ClaimAsync(claim, false, cancellationToken);

        /// <summary>Returns after the saved reward's flight has finished.</summary>
        public Task<RewardClaimResult> ClaimAndPresentAsync(RewardClaim claim,
            CancellationToken cancellationToken = default) => ClaimAsync(claim, true, cancellationToken);

        private async Task<RewardClaimResult> ClaimAsync(RewardClaim claim, bool waitForPresentation,
            CancellationToken cancellationToken)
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
            RewardReservation reservation = _presentation?.ReserveUpcoming(grant.Items);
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

            if (reservation != null)
            {
                var request = new RewardPresentationRequest(reservation, claim.Origin, claim.StyleId, claim.Fly);
                if (waitForPresentation)
                {
                    await RewardFlight.PlayAsync(_presentation, request, cancellationToken);
                }
                else
                {
                    RewardFlight.Start(_presentation, request, cancellationToken);
                }
            }

            return new RewardClaimResult(
                claim.AdBonus == null ? RewardClaimOutcome.Claimed : RewardClaimOutcome.ClaimedWithBonus, grant.Items);
        }
    }
}
