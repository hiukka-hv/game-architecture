using System;
using System.Collections.Generic;
using Game.Bootstrap;
using Game.Gameplay;
using Game.Persistent;
using UnityEngine;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.Bootstrap;
using UnityArchitect.Platforms.Unity.Resource;

namespace Game.Mission
{
    /// <summary>
    /// Registers the sample mission mode: its save definitions and legacy import (needed at boot, before the save
    /// loads) and its gameplay route content loader. Everything else loads with the gameplay route. Installs from
    /// its prefab asset while the application is composed; main thread only.
    /// </summary>
    [AddComponentMenu("Unity Architect/Features/Mission")]
    [DisallowMultipleComponent]
    public sealed class MissionFeatureInstaller : GameFeatureInstaller
    {
        private static readonly IReadOnlyList<Type> InstallationDependencies =
            new[] { typeof(GameplayFeatureInstaller) };

        [SerializeField]
        [ResourceAddress(typeof(MissionModeConfig), "mission/")]
        [Tooltip("The mission settings, loaded when gameplay opens.")]
        private string configAddress = "mission/config";

        [SerializeField]
        private MissionCommitRetryConfig commitRetry = new MissionCommitRetryConfig();

        public override IReadOnlyList<Type> InstallAfter => InstallationDependencies;

        protected override void ValidateFeature()
        {
            if (string.IsNullOrWhiteSpace(configAddress))
            {
                throw new InvalidOperationException("Mission config address is not set.");
            }

            (commitRetry ?? new MissionCommitRetryConfig()).Validate();
        }

        protected override void InstallFeature(ApplicationBuilder builder, UnityApplicationContext context)
        {
            builder.Services.AddSingletonToCollection<IPlayerProgressDefinitionContributor>(
                new MissionPlayerProgressDefinitionContributor());
            builder.Services.AddSingletonToCollection<IPlayerProgressLegacyImporter>(
                new MissionLegacyProgressImporter());
            // Captured now: the loader is built later, after the serialized policy could have changed.
            var retry = new MissionCommitRetryConfig((commitRetry ?? new MissionCommitRetryConfig()).MaxAttempts);
            string address = configAddress;
            builder.Services.AddSingleton<MissionContentLoader>(serviceProvider => new MissionContentLoader(
                serviceProvider.GetRequiredService<GameplayConfig>(), serviceProvider, address, retry));
            builder.Services.AddSingletonToCollection<Game.ApplicationRouting.IApplicationRouteContentLoader>(
                serviceProvider => serviceProvider.GetRequiredService<MissionContentLoader>());
        }
    }
}
