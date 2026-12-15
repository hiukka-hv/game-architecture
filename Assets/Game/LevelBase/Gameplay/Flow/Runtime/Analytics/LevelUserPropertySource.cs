using System;
using System.Collections.Generic;
using Game.Tracking;
using UnityArchitect.Systems.Analytics;

namespace Game.Gameplay
{
    /// <summary>Reports <c>current_level_n</c>, the level the player's campaign would open next, as a user property.</summary>
    internal sealed class LevelUserPropertySource : ITrackingUserPropertySource
    {
        public const string CurrentLevel = "current_level_n";

        private readonly Func<int> _currentLevel;

        public LevelUserPropertySource(Func<int> currentLevel) =>
            _currentLevel = currentLevel ?? throw new ArgumentNullException(nameof(currentLevel));

        public void Collect(IDictionary<string, AnalyticsValue> properties)
        {
            int level = _currentLevel();
            if (level > 0)
            {
                properties[CurrentLevel] = AnalyticsValue.FromInteger(level);
            }
        }
    }
}
