using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using UnityArchitect.Systems.Advertising;

namespace Game.Persistent
{
    /// <summary>
    /// Shows a rewarded placement and says whether the player earned the reward. When the player removed the
    /// placement's format, the reward is earned without an ad. Use it instead of calling the advertising service.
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
            AdvertisingPlacementDefinition placement =
                _catalog.Placements.FirstOrDefault(candidate => candidate.Id == placementId)
                ?? throw new ArgumentException($"Unknown advertising placement '{placementId}'.", nameof(placementId));
            if (_removal.IsRemoved(placement.FormatKey))
            {
                return true;
            }

            Requested?.Invoke(
                new GameAdRequest(placementId, placement.FormatKey, IsLoaded(placementId), trackingPlacement));
            AdvertisingShowResult result = await _advertising.ShowAsync(placementId, cancellationToken);
            return result.Status == AdvertisingShowStatus.RewardEarned;
        }

        private bool IsLoaded(string placementId) =>
            _advertising.Current != null && _advertising.Current.TryGetPlacement(placementId, out var snapshot) &&
            snapshot.Availability == AdvertisingAvailability.Ready;
    }
}
