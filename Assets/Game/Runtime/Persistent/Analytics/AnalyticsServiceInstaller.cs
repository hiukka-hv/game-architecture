using System;
using System.Collections.Generic;
using UnityEngine;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.Analytics;
using UnityArchitect.Platforms.Unity.Scene;

namespace Game.Persistent
{
    [AddComponentMenu("Game/Persistent Services/Analytics")]
    [DisallowMultipleComponent]
    public sealed class AnalyticsServiceInstaller :
        UnitySceneServiceInstaller
    {
        private static readonly IReadOnlyList<Type> ModuleDependencies =
            Array.Empty<Type>();

        [SerializeField]
        private AnalyticsConfig config;

        [Tooltip(
            "Project analytics adapter. Collection follows the assigned " +
            "Analytics Config and is enabled by default.")]
        [SerializeField]
        private UnityAnalyticsProviderFactoryAsset providerFactory;

        public override IReadOnlyList<Type> Dependencies =>
            ModuleDependencies;

        protected override void ValidateConfiguration()
        {
            AnalyticsConfig requiredConfig =
                Require(config, nameof(config));
            requiredConfig.Validate();
            Require(providerFactory, nameof(providerFactory))
                .Validate(requiredConfig);
        }

        protected override void ConfigureServices(
            ServiceCollection services)
        {
            new UnityAnalyticsModule(config, providerFactory)
                .ConfigureServices(services);
        }
    }
}
