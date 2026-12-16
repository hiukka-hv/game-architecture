using System;
using Game.Gameplay;

namespace Game.Mission
{
    [Serializable]
    internal sealed class MissionResultData
    {
        public float BestRemainingSeconds;
        public long LastSequence;
    }
}
