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

        public async Task<bool> ShowAsync(string placementId, CancellationToken cancellationToken = default)
        {
            AdvertisingPlacementDefinition placement =
                _catalog.Placements.FirstOrDefault(candidate => candidate.Id == placementId)
                ?? throw new ArgumentException($"Unknown advertising placement '{placementId}'.", nameof(placementId));
            if (_removal.IsRemoved(placement.FormatKey))
            {
                return true;
            }

            AdvertisingShowResult result = await _advertising.ShowAsync(placementId, cancellationToken);
            return result.Status == AdvertisingShowStatus.RewardEarned;
        }
    }
}
