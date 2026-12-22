using System.Collections.Generic;

namespace Game.Gameplay
{
    /// <summary>
    /// Tracks the level events of every attempt of a level flow. A game may replace it from its own installer
    /// (<c>ReplaceSingleton&lt;ILevelAnalytics&gt;</c>); to only add parameters, register an
    /// <see cref="ILevelAnalyticsContributor"/> instead.
    /// </summary>
    public interface ILevelAnalytics
    {
        void Attach(GameplayLevelFlow flow, IEnumerable<ILevelAnalyticsContributor> contributors);
    }
}
