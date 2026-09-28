using System;

namespace Game.Gameplay
{
    [Serializable]
    internal sealed class MissionResultData
    {
        public float BestRemainingSeconds;
        public long LastSequence;
    }
}
