using System.Collections.Generic;

namespace UnityArchitect.Systems.Entitlements
{
    public interface IEntitlementCatalog
    {
        IReadOnlyList<EntitlementDefinition> Entitlements { get; }
    }
}
