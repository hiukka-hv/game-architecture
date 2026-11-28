using System;
using UnityArchitect.Core.Application;

namespace UnityArchitect.Platforms.Unity.Resource
{
    internal sealed class UnityResourceCompositionValidator :
        IApplicationCompositionValidator
    {
        // Resolving the unloader here creates it during application
        // construction, so its low-memory subscription exists from startup.
        public UnityResourceCompositionValidator(
            UnityLowMemoryAssetUnloader unloader)
        {
            _ = unloader
                ?? throw new ArgumentNullException(nameof(unloader));
        }

        public void Validate()
        {
        }
    }
}
