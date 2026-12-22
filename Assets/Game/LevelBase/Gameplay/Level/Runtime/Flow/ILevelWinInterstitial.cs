using System.Threading;
using System.Threading.Tasks;

namespace Game.Gameplay
{
    /// <summary>
    /// Decides whether to show an interstitial after a won level and shows it. A game may replace it from its own
    /// installer (<c>ReplaceSingleton&lt;ILevelWinInterstitial&gt;</c>); the template's rule shows one every few
    /// levels from a first level, with a cooldown, all from GameplayConfig and remote config.
    /// </summary>
    public interface ILevelWinInterstitial
    {
        /// <summary>Shows the interstitial when it is due after winning <paramref name="levelNumber"/>.</summary>
        Task ShowAfterWinAsync(int levelNumber, CancellationToken cancellationToken);
    }
}
