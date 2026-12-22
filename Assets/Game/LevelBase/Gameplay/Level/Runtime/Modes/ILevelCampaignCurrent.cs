using System.Threading;
using System.Threading.Tasks;

namespace Game.Gameplay
{
    /// <summary>
    /// A campaign whose saved progress can be moved to any level, up or down: the debug popup's level jumps use it
    /// so the game opens at the chosen level next time. Separate from <see cref="ILevelCampaign"/> so a game's own
    /// campaign need not implement it; without it a jump only opens the level.
    /// </summary>
    public interface ILevelCampaignCurrent
    {
        /// <summary>Saves player level <paramref name="number"/> as the next one to play.</summary>
        Task SetCurrentAsync(int number, CancellationToken cancellationToken);
    }
}
