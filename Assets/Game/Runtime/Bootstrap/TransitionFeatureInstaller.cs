using System;
using UnityEngine;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.Bootstrap;
using UnityArchitect.Platforms.Unity.Transition;

namespace Game.Bootstrap
{
    [AddComponentMenu("Unity Architect/Features/Transition")]
    [DisallowMultipleComponent]
    public sealed class TransitionFeatureInstaller :
        GameFeatureInstaller
    {
        [SerializeField]
        private TransitionConfig transitionConfig;

        [SerializeField]
        private UnityTransitionView transitionView;

        protected override void ValidateFeature()
        {
            Require(transitionConfig, nameof(transitionConfig))
                .Validate();

            Require(transitionView, nameof(transitionView))
                .Validate();
        }

        protected override void InstallFeature(
            ApplicationBuilder builder,
            UnityApplicationContext context)
        {
            builder.Services.AddSingleton(transitionConfig);

            builder.Modules.Add(
                new UnityTransitionModule(
                    context,
                    transitionView,
                    transitionConfig));

            builder.Services.AddSingletonToCollection<
                IApplicationCompositionValidator,
                TransitionCompositionValidator>();
        }
    }

    internal sealed class TransitionCompositionValidator :
        IApplicationCompositionValidator
    {
        public TransitionCompositionValidator(
            ITransitionService transitionService)
        {
            _ = transitionService
                ?? throw new ArgumentNullException(
                    nameof(transitionService));
        }

        public void Validate()
        {
        }
    }
}
