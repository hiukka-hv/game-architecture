using System.Collections.Generic;

namespace UnityArchitect.Systems.IAP
{
    /// <summary>
    /// Source of the product definitions the service sells.
    /// </summary>
    public interface IIAPProductCatalog
    {
        /// <summary>Gets the products in catalog order.</summary>
        IReadOnlyList<IAPProductDefinition> Products { get; }
    }
}
