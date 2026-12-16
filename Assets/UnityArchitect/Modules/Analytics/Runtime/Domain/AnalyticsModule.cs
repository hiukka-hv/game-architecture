using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Core.Modules;

[assembly: InternalsVisibleTo(
    "UnityArchitect.Systems.Analytics.Tests")]

namespace UnityArchitect.Systems.Analytics
{
    /// <summary>
    /// Registers the analytics service in the dependency container; the provider comes from another module.
    /// </summary>
    public sealed class AnalyticsModule : IModule
    {
        private static readonly IReadOnlyList<Type> ModuleDependencies =
            Array.Empty<Type>();

        private static readonly ConditionalWeakTable<ServiceCollection, object> Registrations = new ConditionalWeakTable<ServiceCollection, object>();

        public IReadOnlyList<Type> Dependencies => ModuleDependencies;

        public void ConfigureServices(ServiceCollection services)
        {
            if (services == null)
            {
                throw new ArgumentNullException(nameof(services));
            }

            lock (Registrations)
            {
                if (Registrations.TryGetValue(services, out _))
                {
                    return;
                }

                RegisterServices(services);
                Registrations.Add(services, new object());
            }
        }

        private static void RegisterServices(ServiceCollection services)
        {
            services.AddSingleton<AnalyticsService>(
                provider =>
                    new AnalyticsService(
                        provider.GetRequiredService<IAnalyticsProvider>(),
                        provider.GetRequiredService<AnalyticsOptions>(),
                        provider.GetService(typeof(IAnalyticsFlushTrigger))
                            as IAnalyticsFlushTrigger,
                        provider.GetService(typeof(IAnalyticsUserPropertySource))
                            as IAnalyticsUserPropertySource,
                        provider.GetService(typeof(IAnalyticsEventSource))
                            as IAnalyticsEventSource,
                        provider.GetService(typeof(IAnalyticsEventObserver))
                            as IAnalyticsEventObserver,
                        provider.GetService(typeof(IAnalyticsUserPropertyObserver))
                            as IAnalyticsUserPropertyObserver));

            services.AddSingleton<IAnalyticsService>(provider => provider.GetRequiredService<AnalyticsService>());
        }
    }
}
