using System.Collections.Generic;

namespace UnityArchitect.Systems.Privacy
{
    /// <summary>
    /// The declared data-collection purposes that consent is tracked for.
    /// </summary>
    public interface IPrivacyConsentCatalog
    {
        /// <summary>Gets the purposes in catalog order.</summary>
        IReadOnlyList<PrivacyConsentDefinition> Purposes { get; }
    }
}
