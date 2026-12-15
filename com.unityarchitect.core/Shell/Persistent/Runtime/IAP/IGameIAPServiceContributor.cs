using UnityArchitect.Core.DependencyInjection;

namespace Game.Persistent.IAP
{
    /// <summary>
    /// Implemented by a purchase processor factory that brings services of its own (entitlement, packs, reports);
    /// the IAP installer registers them next to the IAP module.
    /// </summary>
    public interface IGameIAPServiceContributor
    {
        void RegisterServices(ServiceCollection services);
    }
}
