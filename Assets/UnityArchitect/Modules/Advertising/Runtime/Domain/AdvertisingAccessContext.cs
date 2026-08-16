using System;

namespace UnityArchitect.Systems.Advertising
{
    public enum AdvertisingAccessOperation
    {
        Preload = 0,
        Present = 1
    }

    public readonly struct AdvertisingAccessContext
    {
        public AdvertisingPlacementDefinition Placement { get; }
        public AdvertisingAccessOperation Operation { get; }

        public AdvertisingAccessContext(
            AdvertisingPlacementDefinition placement,
            AdvertisingAccessOperation operation)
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

    public interface IAdvertisingOperationAccessPolicy
    {
        AdvertisingAccessDecision Evaluate(
            AdvertisingAccessContext context);
    }
}
