using System;

namespace UnityArchitect.Systems.Advertising
{
    public readonly struct AdvertisingAccessContext
    {
        public AdvertisingPlacementDefinition Placement { get; }
        public AdvertisingAccessOperation Operation { get; }

        public AdvertisingAccessContext(AdvertisingPlacementDefinition placement, AdvertisingAccessOperation operation)
        {
            Placement = placement
                ?? throw new ArgumentNullException(nameof(placement));

            if (!Enum.IsDefined(typeof(AdvertisingAccessOperation), operation))
            {
                throw new ArgumentOutOfRangeException(nameof(operation));
            }

            Operation = operation;
        }
    }
}
