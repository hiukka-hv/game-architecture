using System;

namespace UnityArchitect.Systems.Advertising
{
    public sealed class AllowAllAdvertisingAccessPolicy :
        IAdvertisingAccessPolicy,
        IAdvertisingOperationAccessPolicy
    {
        public AdvertisingAccessDecision Evaluate(AdvertisingPlacementDefinition placement)
        {
            return AdvertisingAccessDecision.Allow();
        }

        public AdvertisingAccessDecision Evaluate(AdvertisingAccessContext context)
        {
            return AdvertisingAccessDecision.Allow();
        }

        public void Dispose()
        {
        }
    }
}
