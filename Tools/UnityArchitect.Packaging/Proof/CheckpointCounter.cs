using System;

namespace UnityArchitect.Systems.DistributionProbe
{
    public sealed class CheckpointCounter
    {
        public int Value { get; private set; }

        public void Add(int amount)
        {
            if (amount < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(amount));
            }

            Value = checked(Value + amount);
        }
    }
}
