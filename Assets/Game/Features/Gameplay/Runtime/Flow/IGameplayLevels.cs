using System.Threading.Tasks;
using UnityArchitect.Systems.LevelFlow;

namespace Game.Gameplay
{
    /// <summary>The current level of the gameplay route, for presenters that offer retry and next level.</summary>
    internal interface IGameplayLevels
    {
        LevelFlowState State { get; }
        bool HasNext { get; }
        Task<bool> RetryAsync();
        Task<bool> NextAsync();
    }
}
