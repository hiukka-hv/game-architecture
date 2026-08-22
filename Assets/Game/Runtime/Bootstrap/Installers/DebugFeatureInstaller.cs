using System;
using System.Collections.Generic;
using Game.Debugging;
using UnityEngine;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Core.Diagnostics;
using UnityArchitect.GameFlow;
using UnityArchitect.Platforms.Unity.Bootstrap;
using UnityArchitect.Platforms.Unity.Diagnostics;
using UnityArchitect.Platforms.Unity.Scene;

namespace Game.Bootstrap
{
    // Composes the mobile-friendly runtime diagnostics pages.
    [AddComponentMenu("Unity Architect/Features/Runtime Debug")]
    [DisallowMultipleComponent]
    public sealed class DebugFeatureInstaller : GameFeatureInstaller
    {
        private static readonly IReadOnlyList<Type> InstallationDependencies =
            new[]
            {
                typeof(GameFlowFeatureInstaller)
            };

        public override IReadOnlyList<Type> InstallAfter =>
            InstallationDependencies;

        [SerializeField]
        private RuntimeDebugConfig debugConfig;

        protected override void ValidateFeature()
        {
            Require(debugConfig, nameof(debugConfig)).Validate();
        }

        protected override void InstallFeature(
            ApplicationBuilder builder,
            UnityApplicationContext context)
        {
            builder.Services.AddSingleton(debugConfig);

            builder.Services.AddSingletonToCollection<IDebugPageProvider>(
                provider => new ApplicationDebugPageProvider(provider));
            builder.Services.AddSingletonToCollection<IDebugPageProvider>(
                provider => new ServiceHealthDebugPageProvider(provider));
            builder.Services.AddSingletonToCollection<IDebugPageProvider>(
                provider => new StartupDebugPageProvider(
                    provider.GetRequiredService<IGameFlowDiagnostics>(),
                    provider.GetRequiredService<IGameFlowProgress>()));
            builder.Services.AddSingletonToCollection<IDebugPageProvider>(
                provider => new TimeDebugPageProvider(provider));
            builder.Services.AddSingletonToCollection<IDebugPageProvider>(
                provider => new LocalizationDebugPageProvider(provider));
            builder.Services.AddSingletonToCollection<IDebugPageProvider>(
                provider => new SceneDebugPageProvider(
                    provider,
                    provider.GetRequiredService<SceneCatalog>()));
            builder.Services.AddSingletonToCollection<IDebugPageProvider>(
                provider => new SettingsDebugPageProvider(provider));
            builder.Services.AddSingletonToCollection<IDebugPageProvider>(
                provider => new DeviceDebugPageProvider(provider));
            builder.Services.AddSingletonToCollection<IDebugPageProvider>(
                provider => new AudioDebugPageProvider(provider));
            builder.Services.AddSingletonToCollection<IDebugPageProvider>(
                provider => new ResourceDebugPageProvider(provider));

            if (context.IsValidation ||
                !debugConfig.ShouldEnable())
            {
                return;
            }

            UnityRuntimeDebugHost host =
                context.Host.GetComponent<UnityRuntimeDebugHost>();

            if (host == null)
            {
                host = context.Host.AddComponent<UnityRuntimeDebugHost>();
            }

            host.Configure(debugConfig);
        }
    }
}
