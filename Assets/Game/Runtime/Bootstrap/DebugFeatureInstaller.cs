using Game.Debugging;
using UnityEngine;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Core.Diagnostics;
using UnityArchitect.GameFlow;
using UnityArchitect.Platforms.Unity.Bootstrap;
using UnityArchitect.Platforms.Unity.Diagnostics;

namespace Game.Bootstrap
{
    // Composes the mobile-friendly runtime diagnostics pages.
    [AddComponentMenu("Unity Architect/Features/Runtime Debug")]
    [DisallowMultipleComponent]
    public sealed class DebugFeatureInstaller : GameFeatureInstaller
    {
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
                provider => new ModuleDebugPageProvider(provider));
            builder.Services.AddSingletonToCollection<IDebugPageProvider>(
                provider => new LifecycleDebugPageProvider(provider));
            builder.Services.AddSingletonToCollection<IDebugPageProvider>(
                provider => new PoolingDebugPageProvider(provider));
            builder.Services.AddSingletonToCollection<IDebugPageProvider>(
                provider => new EventBusDebugPageProvider(provider));
            builder.Services.AddSingletonToCollection<IDebugPageProvider>(
                provider => new TimeDebugPageProvider(provider));
            builder.Services.AddSingletonToCollection<IDebugPageProvider>(
                provider => new TransitionDebugPageProvider(
                    provider,
                    provider.GetRequiredService<
                        UnityArchitect.Platforms.Unity.Transition.TransitionConfig>()));
            builder.Services.AddSingletonToCollection<IDebugPageProvider>(
                provider => new FeatureFlagsDebugPageProvider(provider));
            builder.Services.AddSingletonToCollection<IDebugPageProvider>(
                provider => new SchedulerDebugPageProvider(provider));
            builder.Services.AddSingletonToCollection<IDebugPageProvider>(
                provider => new LocalizationDebugPageProvider(provider));
            builder.Services.AddSingletonToCollection<IDebugPageProvider>(
                provider => new NetworkDebugPageProvider(provider));
            builder.Services.AddSingletonToCollection<IDebugPageProvider>(
                provider => new SceneDebugPageProvider(
                    provider,
                    provider.GetRequiredService<SceneCatalog>()));
            builder.Services.AddSingletonToCollection<IDebugPageProvider>(
                provider => new SettingsDebugPageProvider(provider));
            builder.Services.AddSingletonToCollection<IDebugPageProvider>(
                provider => new SaveDebugPageProvider(provider));
            builder.Services.AddSingletonToCollection<IDebugPageProvider>(
                provider => new AudioDebugPageProvider(provider));
            builder.Services.AddSingletonToCollection<IDebugPageProvider>(
                provider => new ResourceDebugPageProvider(provider));
            builder.Services.AddSingletonToCollection<IDebugPageProvider>(
                provider => new InputDebugPageProvider(provider));
            builder.Services.AddSingletonToCollection<IDebugPageProvider>(
                provider => new LoggingDebugPageProvider(provider));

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
