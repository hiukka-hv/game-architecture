using System;
using System.Collections.Generic;
using Game.Configuration;
using Game.Debugging;
using Game.Flow;
using UnityEngine;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Core.Diagnostics;
using UnityArchitect.Core.Modules;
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
        private DiagnosticsUiConfig debugConfig;

        private bool _isDiagnosticsEnabled;
        private DebugOverlaySettings _overlays;

        internal void ConfigureAvailability(bool isDiagnosticsEnabled, DebugOverlaySettings overlays = null)
        {
            _isDiagnosticsEnabled = isDiagnosticsEnabled;
            _overlays = overlays;
        }

        protected override void PrepareConfiguration(GameConfigOverrides overrides)
        {
            debugConfig = overrides.Resolve(debugConfig);
        }

        protected override void ValidateFeature()
        {
            Require(debugConfig, nameof(debugConfig)).Validate();
        }

        protected override void InstallFeature(
            ApplicationBuilder builder,
            UnityApplicationContext context)
        {
            builder.Services.AddSingleton(debugConfig);

            if (context.IsValidation || !_isDiagnosticsEnabled)
            {
                return;
            }

            AddRuntimePages(builder.Services);

            UnityRuntimeDebugHost host =
                context.Host.GetComponent<UnityRuntimeDebugHost>();

            if (host == null)
            {
                host = context.Host.AddComponent<UnityRuntimeDebugHost>();
            }

            host.Configure(debugConfig, _isDiagnosticsEnabled);
            host.ConfigureOverlays(_overlays);
            builder.Services.AddSingleton(host);
            AddDataPages(builder.Services);
            AddLogsPage(builder, context, host);
        }

        private void AddRuntimePages(ServiceCollection services)
        {
            services.AddSingletonToCollection<IDebugPageProvider>(
                provider => new ApplicationDebugPageProvider(
                    CreateServiceAccessor(provider),
                    provider.GetRequiredService<GameRuntimeOptions>()));
            services.AddSingletonToCollection<IDebugPageProvider>(
                provider => new ServiceHealthDebugPageProvider(
                    CreateServiceAccessor(provider)));
            services.AddSingletonToCollection<IDebugPageProvider>(
                provider => new StartupDebugPageProvider(
                    provider.GetRequiredService<IGameFlowDiagnostics>(),
                    provider.GetRequiredService<IGameFlowProgress>()));
            services.AddSingletonToCollection<IDebugPageProvider>(
                provider => new TimeDebugPageProvider(
                    CreateServiceAccessor(provider)));
            services.AddSingletonToCollection<IDebugPageProvider>(
                provider => new SceneDebugPageProvider(
                    CreateServiceAccessor(provider),
                    provider.GetRequiredService<SceneCatalog>()));
            services.AddSingletonToCollection<IDebugPageProvider>(
                provider => new DeviceDebugPageProvider(
                    CreateServiceAccessor(provider)));
            services.AddSingletonToCollection<IDebugPageProvider>(
                provider => new AudioDebugPageProvider(
                    CreateServiceAccessor(provider)));
            services.AddSingletonToCollection<IDebugPageProvider>(
                provider => new ResourceDebugPageProvider(
                    CreateServiceAccessor(provider)));
        }

        private void AddDataPages(ServiceCollection services)
        {
            DebugDataEditorRegistry dataEditors = new DebugDataEditorRegistry();
            services.AddSingleton(dataEditors);
            services.AddSingletonToCollection<IDebugPageProvider>(
                provider => new SaveDataDebugPageProvider(CreateServiceAccessor(provider), dataEditors));
            services.AddSingletonToCollection<IDebugPageProvider>(
                provider => new PlayerProgressDebugPageProvider(CreateServiceAccessor(provider)));
            services.AddSingletonToCollection<IDebugPageProvider>(
                provider => new RemoteConfigDebugPageProvider(CreateServiceAccessor(provider)));
        }

        private static void AddLogsPage(
            ApplicationBuilder builder, UnityApplicationContext context, UnityRuntimeDebugHost host)
        {
            UnityRuntimeLogBuffer logs = context.Host.GetComponent<UnityRuntimeLogBuffer>();
            if (logs == null)
            {
                logs = context.Host.AddComponent<UnityRuntimeLogBuffer>();
            }
            LogsDebugPageProvider logsPage = new LogsDebugPageProvider(logs);
            builder.Services.AddSingletonToCollection<IDebugPageProvider>(provider => logsPage);
            host.ConfigureLogShortcut(logs, logsPage.Id, logsPage.ShowErrors);
            builder.Modules.Add(new DebugLifetimeModule(host));
        }

        private static DebugServiceAccessor CreateServiceAccessor(
            IServiceProvider applicationServices)
        {
            return new DebugServiceAccessor(
                applicationServices,
                applicationServices.GetRequiredService<
                    ISharedServiceProvider>());
        }

        private sealed class DebugLifetimeModule : IModule
        {
            private static readonly IReadOnlyList<Type> ModuleDependencies =
                new[] { typeof(GameFlowModule), typeof(OptionalServicesStartupModule) };
            private readonly UnityRuntimeDebugHost _host;

            public DebugLifetimeModule(UnityRuntimeDebugHost host)
            {
                _host = host;
            }

            public IReadOnlyList<Type> Dependencies => ModuleDependencies;

            public void ConfigureServices(ServiceCollection services)
            {
                services.AddSingletonToCollection<IApplicationShutdownHandler>(provider => _host);
            }
        }
    }
}
