using System;
using System.Collections.Generic;
using Game.ApplicationRouting;
using UnityEngine;
using UnityArchitect.Core.Application;
using UnityArchitect.Platforms.Unity.Bootstrap;

namespace Game.Bootstrap
{
    [AddComponentMenu("Unity Architect/Features/Application Routing")]
    [DisallowMultipleComponent]
    public sealed class ApplicationRoutingFeatureInstaller :
        GameFeatureInstaller
    {
        private static readonly IReadOnlyList<Type> InstallationDependencies =
            new[]
            {
                typeof(InputFeatureInstaller),
                typeof(LoadingFeatureInstaller),
                typeof(SceneFeatureInstaller),
                typeof(TransitionFeatureInstaller)
            };

        public override IReadOnlyList<Type> InstallAfter =>
            InstallationDependencies;

        [SerializeField]
        private ApplicationRoutingConfig routingConfig;

        protected override void ValidateFeature()
        {
            Require(routingConfig, nameof(routingConfig))
                .Validate();
        }

        protected override void InstallFeature(
            ApplicationBuilder builder,
            UnityApplicationContext context)
        {
            builder.Modules.Add(new ApplicationRoutingModule(routingConfig));
        }
    }
}
