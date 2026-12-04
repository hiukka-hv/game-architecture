using UnityArchitect.Systems.LevelFlow;

namespace Game.Gameplay
{
    /// <summary>
    /// The levels of one mode: which level to open next and how a win is saved. Created per gameplay route by
    /// <see cref="LevelMode.CreateCampaign"/>; main thread only.
    /// </summary>
    public interface ILevelCampaign : ILevelProgression
    {
        /// <summary>The level to open when the route starts, usually the first one not yet won.</summary>
        LevelSelection Continue();
    }
}
