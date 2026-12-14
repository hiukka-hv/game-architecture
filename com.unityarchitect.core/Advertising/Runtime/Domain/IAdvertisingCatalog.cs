using System.Collections.Generic;

namespace UnityArchitect.Systems.Advertising
{
    /// <summary>
    /// Source of the placement definitions the service manages.
    /// </summary>
    public interface IAdvertisingCatalog
    {
        /// <summary>Gets the placements in catalog order.</summary>
        IReadOnlyList<AdvertisingPlacementDefinition> Placements { get; }
    }
}
