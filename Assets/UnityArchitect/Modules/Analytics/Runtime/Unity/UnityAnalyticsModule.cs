using System;
using System.Collections.Generic;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Core.Modules;
using UnityArchitect.Platforms.Unity.Lifecycle;
using UnityArchitect.Systems.Analytics;

namespace UnityArchitect.Platforms.Unity.Analytics
{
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

        public UnityAnalyticsModule(
            AnalyticsConfig config,
            UnityAnalyticsProviderFactoryAsset providerFactory)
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
    }
}
