using System;
using UnityEngine;
using UnityEngine.Serialization;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;

namespace UnityArchitect.Platforms.Unity.Transition
{
    /// <summary>
    /// Scene component that wires the transition config, visual and input blocker into the application.
    /// </summary>
    [AddComponentMenu(
        "Unity Architect/Transition/Transition Setup")]
    [DisallowMultipleComponent]
    public sealed class UnityTransitionSetup :
        MonoBehaviour
    {
        [SerializeField]
        private TransitionConfig transitionConfig;

        [FormerlySerializedAs("transitionView")]
        [SerializeField]
        private UnityTransitionVisual transitionVisual;

        [SerializeField]
        private UnityTransitionInputBlocker inputBlocker;

        public TransitionConfig Config =>
            transitionConfig;

        public UnityTransitionVisual Visual =>
            transitionVisual;

        public UnityTransitionInputBlocker InputBlocker =>
            inputBlocker;

        public void Configure(ApplicationBuilder builder, Transform applicationRoot)
        {
            if (builder == null)
            {
                throw new ArgumentNullException(nameof(builder));
            }

            if (applicationRoot == null)
            {
                throw new ArgumentNullException(nameof(applicationRoot));
            }

            ValidateSetup();
            builder.Services.AddSingleton(transitionConfig);
            builder.Modules.Add(
                new UnityTransitionModule(
                    applicationRoot,
                    transitionVisual,
                    inputBlocker,
                    transitionConfig));
        }

        public void ValidateSetup()
        {
            if (transitionConfig == null)
            {
                throw new InvalidOperationException("Assign a TransitionConfig to the Transition " + "Setup.");
            }

            if (transitionVisual == null)
            {
                throw new InvalidOperationException("Assign a UnityTransitionVisual to the Transition " + "Setup.");
            }

            if (inputBlocker == null)
            {
                throw new InvalidOperationException(
                    "Assign a UnityTransitionInputBlocker to the " +
                    "Transition Setup.");
            }

            transitionConfig.Validate();
            transitionVisual.Validate();
            inputBlocker.Validate();
        }
    }
}
