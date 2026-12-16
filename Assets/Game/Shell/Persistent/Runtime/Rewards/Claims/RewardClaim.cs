using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Game.Rewards
{
    /// <summary>
    /// What one claim pays and how it shows: the items, the grant's source, id and placement, where the rewards fly
    /// from and the look. With an <see cref="AdBonus"/> the player first watches a rewarded ad and gets the items
    /// times its multiplier. Immutable.
    /// </summary>
    public sealed class RewardClaim
    {
        /// <param name="grantId">Makes the claim pay once, such as <c>daily_3</c>; null pays on every claim.</param>
        /// <param name="placement">Where it is earned, for <c>resource_earn</c>, such as <c>win_popup</c>.</param>
        /// <param name="origin">Where the rewards fly from, such as the claim button; null starts at the target.</param>
        public RewardClaim(IEnumerable<RewardItem> items, string source, string grantId = null, string placement = null,
            RectTransform origin = null, string styleId = null, RewardFlyOverride fly = null,
            RewardAdBonus adBonus = null)
        {
            Items = items?.Where(item => item != null && item.Amount > 0).ToArray()
                ?? throw new ArgumentNullException(nameof(items));
            if (Items.Count == 0)
            {
                throw new ArgumentException("A claim needs at least one reward.", nameof(items));
            }

            Source = string.IsNullOrWhiteSpace(source)
                ? throw new ArgumentException("A claim needs a source.", nameof(source))
                : source;
            GrantId = string.IsNullOrWhiteSpace(grantId) ? null : grantId;
            Placement = placement;
            Origin = origin;
            StyleId = styleId;
            Fly = fly;
            AdBonus = adBonus;
        }

        public IReadOnlyList<RewardItem> Items { get; }
        public string Source { get; }
        public string GrantId { get; }
        public string Placement { get; }
        public RectTransform Origin { get; }
        public string StyleId { get; }
        public RewardFlyOverride Fly { get; }
        public RewardAdBonus AdBonus { get; }

        /// <summary>The items this claim pays when its ad, if any, was watched.</summary>
        public IReadOnlyList<RewardItem> PaidItems => AdBonus == null
            ? Items
            : Items.Select(item => new RewardItem(item.Kind, item.Amount * AdBonus.Multiplier)).ToArray();
    }

    /// <summary>A rewarded ad the player watches first; the claim then pays its items times the multiplier.</summary>
    public sealed class RewardAdBonus
    {
        /// <param name="trackingPlacement">Where the ad shows, for the ad events, such as <c>win_popup</c>.</param>
        public RewardAdBonus(string placementId, long multiplier = 2, string trackingPlacement = null)
        {
            TrackingPlacement = trackingPlacement;
            PlacementId = string.IsNullOrWhiteSpace(placementId)
                ? throw new ArgumentException("A rewarded ad placement is required.", nameof(placementId))
                : placementId;
            Multiplier = multiplier >= 1
                ? multiplier
                : throw new ArgumentOutOfRangeException(nameof(multiplier), multiplier, "The multiplier is at least 1.");
        }

        public string PlacementId { get; }
        public long Multiplier { get; }
        public string TrackingPlacement { get; }
    }

    public enum RewardClaimOutcome
    {
        /// <summary>The rewards were saved and shown.</summary>
        Claimed = 0,

        /// <summary>The ad was watched and the multiplied rewards were saved and shown.</summary>
        ClaimedWithBonus = 1,

        /// <summary>The ad was skipped or not available; nothing was paid.</summary>
        Declined = 2,

        /// <summary>A claim with this grant id was already paid; nothing more was paid.</summary>
        AlreadyClaimed = 3,

        /// <summary>Saving failed; nothing was paid.</summary>
        Failed = 4
    }

    /// <summary>How a claim ended and what it paid.</summary>
    public sealed class RewardClaimResult
    {
        public RewardClaimResult(RewardClaimOutcome outcome, IReadOnlyList<RewardItem> paid = null,
            Exception error = null)
        {
            Outcome = outcome;
            Paid = paid ?? Array.Empty<RewardItem>();
            Error = error;
        }

        public RewardClaimOutcome Outcome { get; }

        /// <summary>The items saved; empty when nothing was paid.</summary>
        public IReadOnlyList<RewardItem> Paid { get; }

        /// <summary>Why saving failed; null otherwise.</summary>
        public Exception Error { get; }

        public bool Succeeded => Outcome == RewardClaimOutcome.Claimed || Outcome == RewardClaimOutcome.ClaimedWithBonus;
    }
}
