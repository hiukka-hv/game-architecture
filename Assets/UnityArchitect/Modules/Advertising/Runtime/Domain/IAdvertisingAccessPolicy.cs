namespace UnityArchitect.Systems.Advertising
{
    public interface IAdvertisingAccessPolicy
    {
        AdvertisingAccessDecision Evaluate(
            AdvertisingPlacementDefinition placement);
    }

    public sealed class AllowAllAdvertisingAccessPolicy :
        IAdvertisingAccessPolicy
    {
        public AdvertisingAccessDecision Evaluate(
            AdvertisingPlacementDefinition placement)
        {
            return AdvertisingAccessDecision.Allow();
        }
    }
}
