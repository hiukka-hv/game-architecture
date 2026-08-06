using System;
using System.Collections.Generic;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Core.Modules;
using UnityArchitect.Systems.Privacy;

namespace UnityArchitect.Systems.Analytics
{
    public sealed class AnalyticsModule : IModule
    {
        private static readonly IReadOnlyList<Type> ModuleDependencies =
            new[] { typeof(PrivacyModule) };

        public IReadOnlyList<Type> Dependencies => ModuleDependencies;

        public void ConfigureServices(ServiceCollection services)
        {
            if (services == null)
            {
                throw new ArgumentNullException(nameof(services));
            }

            services.AddSingleton<AnalyticsService>(
                provider =>
                    new AnalyticsService(
                        provider.GetRequiredService<IAnalyticsProvider>(),
                        provider.GetRequiredService<
                            IPrivacyConsentService>(),
                        provider.GetRequiredService<AnalyticsOptions>()));

            services.AddSingleton<IAnalyticsService>(
                provider =>
                    provider.GetRequiredService<AnalyticsService>());
        }
    }
}
