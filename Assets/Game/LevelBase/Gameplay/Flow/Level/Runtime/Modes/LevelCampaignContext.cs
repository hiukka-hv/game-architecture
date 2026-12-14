using System;
using Game.Persistent;

namespace Game.Gameplay
{
    /// <summary>What a mode can use to build its campaign when the gameplay route opens. Immutable.</summary>
    public sealed class LevelCampaignContext
    {
        internal LevelCampaignContext(
            string modeId, string defaultLevelAddress, GamePlayerProgressService progress, IServiceProvider services)
        {
            ModeId = modeId;
            DefaultLevelAddress = defaultLevelAddress;
            Progress = progress;
            Services = services;
        }

        public string ModeId { get; }

        /// <summary>The level address set in the gameplay config, used by the default campaign.</summary>
        public string DefaultLevelAddress { get; }

        /// <summary>Saved player progress; null when the route runs without it (isolated tests).</summary>
        public GamePlayerProgressService Progress { get; }

        public IServiceProvider Services { get; }
    }
}
