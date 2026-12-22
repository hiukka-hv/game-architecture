using System;
using System.Threading;
using System.Threading.Tasks;
using Game.Rewards;
using UnityArchitect.Systems.Logging;
using UnityEngine;

namespace Game.Gameplay
{
    /// <summary>
    /// The win double's rewarded placement, the placement its ad events and <c>resource_earn</c> report, and the
    /// first level that offers it, with an optional remote config key replacing that level. An empty placement
    /// offers nothing.
    /// </summary>
    internal sealed class LevelWinDoubleSettings
    {
        public LevelWinDoubleSettings(string placementId, string trackingPlacement, int firstLevel,
            string firstLevelKey = null)
        {
            PlacementId = placementId ?? string.Empty;
            TrackingPlacement = trackingPlacement ?? string.Empty;
            FirstLevel = Math.Max(1, firstLevel);
            FirstLevelKey = firstLevelKey;
        }

        public string PlacementId { get; }
        public string TrackingPlacement { get; }
        public int FirstLevel { get; }
        public string FirstLevelKey { get; }
    }

    /// <summary>
    /// Offers a rewarded ad on a won level from the first level on, once per won attempt, and then pays the win's
    /// rewards a second time through <see cref="RewardClaims"/> as a <c>rewarded_ad</c> grant, so the player ends
    /// with twice the win. The first level is read from remote config on every win. Main thread only.
    /// </summary>
    internal sealed class LevelWinDouble : ILevelWinDouble
    {
        private const string GrantSuffix = "_double";

        private readonly LevelWinDoubleSettings _settings;
        private readonly Func<string, long?> _remoteInteger;
        private readonly RewardClaims _claims;
        private readonly ILogService _logging;

        public LevelWinDouble(LevelWinDoubleSettings settings, Func<string, long?> remoteInteger, RewardClaims claims,
            ILogService logging)
        {
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _remoteInteger = remoteInteger ?? (_ => null);
            _claims = claims;
            _logging = (logging ?? throw new ArgumentNullException(nameof(logging))).For<LevelWinDouble>();
        }

        /// <summary>The grant id of the double of one won attempt; paid at most once.</summary>
        public static string GrantId(LevelOutcome outcome) =>
            LevelWinRewards.GrantId(outcome.ModeId, outcome.LevelNumber, outcome.RunId) + GrantSuffix;

        public bool IsOffered(LevelOutcome outcome) =>
            _claims != null && Allows(outcome) && !_claims.WasClaimed(GrantId(outcome));

        /// <summary>The rules without the payment: a placement, a win that paid, and the first level reached.</summary>
        internal bool Allows(LevelOutcome outcome) =>
            !string.IsNullOrEmpty(_settings.PlacementId) && outcome != null && outcome.Won &&
            outcome.Rewards.Count > 0 && outcome.LevelNumber >= FirstLevel();

        public async Task<bool> ClaimAsync(LevelOutcome outcome, RectTransform origin,
            CancellationToken cancellationToken)
        {
            if (!IsOffered(outcome))
            {
                return false;
            }

            string tracking = string.IsNullOrEmpty(_settings.TrackingPlacement) ? null : _settings.TrackingPlacement;
            var claim = new RewardClaim(outcome.Rewards, RewardSource.RewardedAd, GrantId(outcome), tracking, origin,
                adBonus: new RewardAdBonus(_settings.PlacementId, 1, tracking));
            RewardClaimResult result = await _claims.ClaimAndPresentAsync(claim, cancellationToken);
            if (result.Outcome == RewardClaimOutcome.Failed)
            {
                _logging.Error("Paying the level win double failed.", result.Error);
            }

            return result.Outcome == RewardClaimOutcome.ClaimedWithBonus;
        }

        private int FirstLevel()
        {
            string key = _settings.FirstLevelKey;
            long? remote = string.IsNullOrEmpty(key) ? null : _remoteInteger(key);
            return remote.HasValue ? (int)Math.Max(1, Math.Min(int.MaxValue, remote.Value)) : _settings.FirstLevel;
        }
    }
}
