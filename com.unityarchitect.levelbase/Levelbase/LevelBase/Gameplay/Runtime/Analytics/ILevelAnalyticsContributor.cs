using System.Collections.Generic;
using UnityArchitect.Systems.Analytics;

namespace Game.Gameplay
{
    /// <summary>
    /// Adds a game's own parameters to <c>level_start</c>, <c>level_end</c> and <c>level_exit</c>,
    /// such as items cleared or combos.
    /// Register with <c>services.AddSingletonToCollection&lt;ILevelAnalyticsContributor&gt;(…)</c> from the feature's
    /// installer or the gameplay scene; both are read.
    /// </summary>
    public interface ILevelAnalyticsContributor
    {
        /// <param name="eventName"><see cref="LevelAnalytics.StartEvent"/>, <see cref="LevelAnalytics.EndEvent"/> or
        /// <see cref="LevelAnalytics.ExitEvent"/>.</param>
        /// <param name="parameters">Add lowercase snake_case names; the template's own names are already set.</param>
        void Fill(LevelSession session, string eventName, IDictionary<string, AnalyticsValue> parameters);
    }
}
