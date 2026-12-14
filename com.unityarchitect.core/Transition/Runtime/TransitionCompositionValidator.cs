using System;
using UnityEngine;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Core.Modules;

namespace UnityArchitect.Platforms.Unity.Transition
{
    internal sealed class TransitionCompositionValidator :
        IApplicationCompositionValidator
    {
        // Resolving the service here creates it during application
        // construction, so the boot cover or reveal state is applied to the
        // transition visual before the first frame of startup.
        public TransitionCompositionValidator(ITransitionService transitionService)
        {
            _ = transitionService
                ?? throw new ArgumentNullException(nameof(transitionService));
        }

        public void Validate()
        {
        }
    }
}
