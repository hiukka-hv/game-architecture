using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Core.Modules;

[assembly: InternalsVisibleTo(
    "UnityArchitect.Systems.Analytics.Tests")]

namespace UnityArchitect.Systems.Analytics
{
    public sealed class AnalyticsModule : IModule
    {
        private static readonly IReadOnlyList<Type> ModuleDependencies =
            Array.Empty<Type>();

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
                        provider.GetRequiredService<AnalyticsOptions>(),
                        provider.GetService(typeof(IAnalyticsFlushTrigger))
                            as IAnalyticsFlushTrigger,
                        provider.GetService(
                                typeof(IAnalyticsUserPropertySource))
                            as IAnalyticsUserPropertySource,
                        provider.GetService(typeof(IAnalyticsEventSource))
                            as IAnalyticsEventSource,
                        provider.GetService(typeof(IAnalyticsEventObserver))
                            as IAnalyticsEventObserver));

            services.AddSingleton<IAnalyticsService>(
                provider =>
                    provider.GetRequiredService<AnalyticsService>());
        }
    }
}
