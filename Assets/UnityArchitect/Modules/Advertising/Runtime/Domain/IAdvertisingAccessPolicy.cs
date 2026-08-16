using System;

namespace UnityArchitect.Systems.Advertising
{
    public interface IAdvertisingAccessPolicy : IDisposable
    {
        AdvertisingAccessDecision Evaluate(
            AdvertisingPlacementDefinition placement);
    }

    public interface IAdvertisingAccessPolicyChangeSource
    {
        event Action Changed;
    }

    public sealed class AllowAllAdvertisingAccessPolicy :
        IAdvertisingAccessPolicy,
        IAdvertisingOperationAccessPolicy
    {
        public AdvertisingAccessDecision Evaluate(
            AdvertisingPlacementDefinition placement)
        {
            return AdvertisingAccessDecision.Allow();
        }

        public AdvertisingAccessDecision Evaluate(
            AdvertisingAccessContext context)
        {
            return AdvertisingAccessDecision.Allow();
        }

        public void Dispose()
        {
        }
    }
}
