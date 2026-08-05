using System.Collections.Generic;

namespace UnityArchitect.Systems.Advertising
{
    public interface IAdvertisingCatalog
    {
        IReadOnlyList<AdvertisingPlacementDefinition> Placements { get; }
    }
}
