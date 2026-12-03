using System;
using UnityArchitect.Core.Application;

namespace UnityArchitect.Platforms.Unity.Lifecycle
{
    internal sealed class UnityLifecycleCompositionValidator :
        IApplicationCompositionValidator
    {
        // Resolving the lifecycle here creates it on the main thread during
        // application construction and attaches its driver to the host, so
        // pause and focus changes are observed from startup.
        public UnityLifecycleCompositionValidator(IUnityLifecycle lifecycle)
        {
            _ = lifecycle
                ?? throw new ArgumentNullException(nameof(lifecycle));
        }

        public void Validate()
        {
        }
    }
}
