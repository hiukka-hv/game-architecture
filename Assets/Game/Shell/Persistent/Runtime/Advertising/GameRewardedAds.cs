using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using UnityArchitect.Systems.Advertising;

namespace Game.Persistent
{
    /// <summary>
    /// Shows a rewarded placement and says whether the player earned the reward. When the player removed the
    /// placement's format, by purchase or debug, the reward is earned without an ad. Use it instead of calling the
    /// advertising service for every rewarded ad.
    /// <see cref="Requested"/> is raised on the caller's thread before each ad is asked for, with whether one was
    /// already loaded.
    /// </summary>
    public sealed class GameRewardedAds
    {
        private readonly IAdvertisingService _advertising;
        private readonly IAdvertisingCatalog _catalog;
        private readonly AdRemoval _removal;

        public GameRewardedAds(IAdvertisingService advertising, IAdvertisingCatalog catalog, AdRemoval removal)
        {
            _advertising = advertising ?? throw new ArgumentNullException(nameof(advertising));
            _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
            _removal = removal ?? throw new ArgumentNullException(nameof(removal));
        }

        /// <summary>Raised before an ad is shown, not when its format was removed.</summary>
        public event Action<GameAdRequest> Requested;

        public Task<bool> ShowAsync(string placementId, CancellationToken cancellationToken = default) =>
            ShowAsync(placementId, null, cancellationToken);

        /// <param name="trackingPlacement">Where the game shows it, such as <c>buy_booster</c>; the ad events report it
        /// in place of the ad placement id.</param>
        public async Task<bool> ShowAsync(string placementId, string trackingPlacement,
            CancellationToken cancellationToken = default)
        {
            AdvertisingShowResult result = await ShowResultAsync(placementId, trackingPlacement, cancellationToken);
            return result.RewardEarned;
        }

        /// <summary>Like the advertising service's check, but a removed format is always allowed: it needs no ad.</summary>
        public AdvertisingAccessDecision CanShow(string placementId) =>
            IsRemoved(placementId) ? AdvertisingAccessDecision.Allow() : _advertising.CanShow(placementId);

        /// <summary>
        /// The ad's whole result, for callers that tell a missing ad from a skipped one. A removed format gives
        /// <see cref="AdvertisingShowStatus.RewardEarned"/> without an ad.
        /// </summary>
        public async Task<AdvertisingShowResult> ShowResultAsync(string placementId, string trackingPlacement = null,
            CancellationToken cancellationToken = default)
        {
            AdvertisingPlacementDefinition placement = Require(placementId);
            if (_removal.IsRemoved(placement.FormatKey))
            {
                return new AdvertisingShowResult(string.Empty, placementId, AdvertisingShowStatus.RewardEarned,
                    $"The player removed {placement.FormatKey} ads.");
            }

            Requested?.Invoke(
                new GameAdRequest(placementId, placement.FormatKey, IsLoaded(placementId), trackingPlacement));
            AdvertisingShowResult result = await _advertising.ShowAsync(placementId, cancellationToken);
            if (result.Status == AdvertisingShowStatus.NotReady)
            {
                RequestLoad(placementId);
            }

            return result;
        }

        /// <summary>
        /// Starts loading the placement now when no ad is ready or loading, instead of waiting for the provider's next
        /// retry. Call it when a player looks for an ad and none is there. Returns at once; a failure is left to the
        /// provider's retries.
        /// </summary>
        public void RequestLoad(string placementId)
        {
            if (!IsRemoved(placementId) && !IsLoaded(placementId))
            {
                _ = LoadAsync(placementId);
            }
        }

        private async Task LoadAsync(string placementId)
        {
            try
            {
                await _advertising.PreloadAsync(placementId);
            }
            catch (Exception)
            {
                // The provider reports the failed load and retries it; nobody waits for this one.
            }
        }

        private bool IsRemoved(string placementId) => _removal.IsRemoved(Require(placementId).FormatKey);

        private AdvertisingPlacementDefinition Require(string placementId) =>
            _catalog.Placements.FirstOrDefault(candidate => candidate.Id == placementId)
            ?? throw new ArgumentException($"Unknown advertising placement '{placementId}'.", nameof(placementId));

        private bool IsLoaded(string placementId) =>
            _advertising.Current != null && _advertising.Current.TryGetPlacement(placementId, out var snapshot) &&
            snapshot.Availability == AdvertisingAvailability.Ready;
    }
}
