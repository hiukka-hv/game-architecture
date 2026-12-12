using System.Threading.Tasks;
using UnityArchitect.Systems.LevelFlow;

namespace Game.Gameplay
{
    /// <summary>The current level of the gameplay route, for presenters that offer retry and next level.</summary>
    public interface IGameplayLevels
    {
        LevelFlowState State { get; }
        bool HasNext { get; }
        Task<bool> RetryAsync();
        Task<bool> NextAsync();

        /// <summary>The player's level number of the current attempt, or 0 when none.</summary>
        int LevelNumber { get; }

        /// <summary>True when the current run was lost and the mode moves the player on anyway.</summary>
        bool CanSkip { get; }

        /// <summary>Saves a lost run as passed and opens the next level, when <see cref="CanSkip"/>.</summary>
        Task<bool> SkipAsync();

        /// <summary>Opens player level <paramref name="number"/> of the current mode's campaign.</summary>
        Task<bool> PlayLevelAsync(int number);

        /// <summary>Raised after the mode's win or lose delay, when the result of an attempt should be shown.</summary>
        event System.Action<LevelOutcome> OutcomeSettled;
    }
}
