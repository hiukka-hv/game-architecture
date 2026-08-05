using System.Collections.Generic;

namespace UnityArchitect.Systems.IAP
{
    public interface IIAPProductCatalog
    {
        IReadOnlyList<IAPProductDefinition> Products { get; }
    }
}
