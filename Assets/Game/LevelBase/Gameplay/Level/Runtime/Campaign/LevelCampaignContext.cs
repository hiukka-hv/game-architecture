using System;
using Game.Persistent;

namespace Game.Gameplay
{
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

        public string DefaultLevelAddress { get; }

        public GamePlayerProgressService Progress { get; }

        public IServiceProvider Services { get; }
    }
}
