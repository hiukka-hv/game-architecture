using System;
using Game.Gameplay;

namespace Game.Mission
{
    [Serializable]
    internal sealed class MissionRewardData
    {
        public int CoinBalance;
        public long LastClaimedSequence;
    }
}
