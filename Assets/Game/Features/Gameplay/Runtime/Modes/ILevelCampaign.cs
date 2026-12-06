using System.Threading;
using System.Threading.Tasks;
using UnityArchitect.Systems.LevelFlow;

namespace Game.Gameplay
{
    /// <summary>
    /// The levels of one mode: which level to open next, which level a number maps to and how a win (or a loss that
    /// still advances) is saved. Created per gameplay route; main thread only.
    /// </summary>
    public interface ILevelCampaign : ILevelProgression
    {
        /// <summary>The level to open when the route starts, usually the first one not yet won.</summary>
        LevelSelection Continue();

        /// <summary>Player level <paramref name="number"/>, or null when the campaign has no such level.</summary>
        LevelSelection Preview(int number);

        /// <summary>True when a lost level still moves the player on (configured per mode).</summary>
        bool AdvancesOnLoss { get; }

        /// <summary>Saves a lost run as passed when <see cref="AdvancesOnLoss"/>; returns the next level or null.</summary>
        Task<LevelSelection> CommitLossAsync(LevelRun run, CancellationToken cancellationToken);
    }
}
