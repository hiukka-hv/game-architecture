using System;
using System.Collections.Generic;
using UnityEngine;
using UnityArchitect.Core.Application;
using UnityArchitect.Platforms.Unity.Bootstrap;
using UnityArchitect.Platforms.Unity.Transition;

namespace Game.Bootstrap
{
    [AddComponentMenu("Unity Architect/Features/Transition")]
    [DisallowMultipleComponent]
    public sealed class TransitionFeatureInstaller :
        GameFeatureInstaller
    {
        private static readonly IReadOnlyList<Type> InstallationDependencies =
            new[]
            {
                typeof(CoreInfrastructureFeatureInstaller)
            };

        public override IReadOnlyList<Type> InstallAfter =>
            InstallationDependencies;

        [SerializeField]
        private UnityTransitionSetup transitionSetup;

        // A feature set's TransitionConfig in place of the setup's own. Not serialized: installers run on the
        // prefab asset.
        private TransitionConfig _config;

        protected override void PrepareConfiguration(GameConfigOverrides overrides)
        {
            _config = transitionSetup != null ? overrides.Resolve(transitionSetup.Config) : null;
        }

        protected override void ValidateFeature()
        {
            Require(transitionSetup, nameof(transitionSetup))
                .ValidateSetup();
            _config?.Validate();
        }

        protected override void InstallFeature(
            ApplicationBuilder builder,
            UnityApplicationContext context)
        {
            transitionSetup.Configure(
                builder,
                context.Root,
                _config ?? transitionSetup.Config);
        }
    }
}
