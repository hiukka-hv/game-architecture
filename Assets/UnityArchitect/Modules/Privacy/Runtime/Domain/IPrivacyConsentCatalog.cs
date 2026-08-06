using System.Collections.Generic;

namespace UnityArchitect.Systems.Privacy
{
    public interface IPrivacyConsentCatalog
    {
        IReadOnlyList<PrivacyConsentDefinition> Purposes { get; }
    }
}
