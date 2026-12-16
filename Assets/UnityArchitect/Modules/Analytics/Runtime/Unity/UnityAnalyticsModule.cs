using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Core.Modules;
using UnityArchitect.Platforms.Unity.Lifecycle;
using UnityArchitect.Systems.Analytics;
using UnityArchitect.Systems.Logging;

[assembly: InternalsVisibleTo(
    "UnityArchitect.Systems.Analytics.Tests")]

namespace UnityArchitect.Platforms.Unity.Analytics
{
    /// <summary>
    /// Registers analytics for Unity from an <see cref="AnalyticsConfig"/> and a provider factory asset.
    /// </summary>
    public sealed class UnityAnalyticsModule : IModule
    {
        private static readonly IReadOnlyList<Type> ModuleDependencies =
            new[]
            {
                typeof(AnalyticsModule),
                typeof(UnityLifecycleModule)
            };

        private readonly AnalyticsConfig _config;
        private readonly UnityAnalyticsProviderFactoryAsset _providerFactory;

        public IReadOnlyList<Type> Dependencies => ModuleDependencies;

        public UnityAnalyticsModule(AnalyticsConfig config, UnityAnalyticsProviderFactoryAsset providerFactory)
        {
            _config = config
                ?? throw new ArgumentNullException(nameof(config));
            _providerFactory = providerFactory
                ?? throw new ArgumentNullException(nameof(providerFactory));
        }

        public void ConfigureServices(ServiceCollection services)
        {
            if (services == null)
            {
                throw new ArgumentNullException(nameof(services));
            }

            _config.Validate();
            _providerFactory.Validate(_config);

            services.AddSingleton(_config.CreateOptions());

            if (LogsEvents(_config))
            {
                services.AddSingleton<AnalyticsConsoleEventObserver>(
                    provider => new AnalyticsConsoleEventObserver(provider.GetService<ILogService>()));
                services.AddSingleton<IAnalyticsEventObserver>(
                    provider => provider.GetRequiredService<AnalyticsConsoleEventObserver>());
                services.AddSingleton<IAnalyticsUserPropertyObserver>(
                    provider => provider.GetRequiredService<AnalyticsConsoleEventObserver>());
            }

            if (_config.HasUserPropertyConfiguration)
            {
                services.AddSingleton<UnityAnalyticsUserPropertySource>(
                    _ => new UnityAnalyticsUserPropertySource(_config));
                services.AddSingleton<IAnalyticsUserPropertySource>(
                    provider =>
                        provider.GetRequiredService<
                            UnityAnalyticsUserPropertySource>());
            }

            if (_config.AnalyticsEventChannel != null)
            {
                services.AddSingleton<UnityAnalyticsEventBridge>(
                    _ => new UnityAnalyticsEventBridge(
                        _config.AnalyticsEventChannel));
                services.AddSingleton<IAnalyticsEventSource>(
                    provider =>
                        provider.GetRequiredService<
                            UnityAnalyticsEventBridge>());
            }

            services.AddSingleton<IAnalyticsProvider>(
                provider =>
                    _providerFactory.CreateProvider(provider)
                    ?? throw new InvalidOperationException(
                        $"Analytics provider factory " +
                        $"'{_providerFactory.name}' returned no provider."));

            services.AddSingleton<UnityAnalyticsLifecycleFlushTrigger>(
                provider =>
                    new UnityAnalyticsLifecycleFlushTrigger(
                        provider.GetRequiredService<IUnityLifecycle>()));
            services.AddSingleton<IAnalyticsFlushTrigger>(
                provider =>
                    provider.GetRequiredService<
                        UnityAnalyticsLifecycleFlushTrigger>());

            new AnalyticsModule().ConfigureServices(services);
        }

        private static bool LogsEvents(AnalyticsConfig config)
        {
#if UNITY_EDITOR
            return config.LogEventsInEditor;
#else
            return config.LogEventsInDevelopmentBuilds && UnityEngine.Debug.isDebugBuild;
#endif
        }
    }
}
