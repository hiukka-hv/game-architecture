using System;

namespace Game.Gameplay
{
    [Serializable]
    internal sealed class MissionRewardData
    {
        public int CoinBalance;
        public long LastClaimedSequence;
    }
}
