using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace Game.Gameplay
{
    /// <summary>
    /// The rewarded ad a won level's result popup offers to pay the win's rewards once more. A game may replace it
    /// from its own installer (<c>ReplaceSingleton&lt;ILevelWinDouble&gt;</c>); the template's rule reads the
    /// placement and the first level from GameplayConfig and remote config.
    /// </summary>
    public interface ILevelWinDouble
    {
        /// <summary>True when the popup should offer the ad for <paramref name="outcome"/>.</summary>
        bool IsOffered(LevelOutcome outcome);

        /// <summary>
        /// Shows the ad and pays the win's rewards again, flying from <paramref name="origin"/>; true once paid,
        /// false when the ad was skipped, missing or the payment failed.
        /// </summary>
        Task<bool> ClaimAsync(LevelOutcome outcome, RectTransform origin, CancellationToken cancellationToken);
    }
}
