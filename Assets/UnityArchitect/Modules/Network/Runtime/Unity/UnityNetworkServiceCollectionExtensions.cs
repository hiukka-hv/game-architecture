using System;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.Lifecycle;
using UnityArchitect.Systems.Network;
using UnityArchitect.Systems.Threading;

namespace UnityArchitect.Platforms.Unity.Network
{
    public static class UnityNetworkServiceCollectionExtensions
    {
        public static ServiceCollection AddUnityNetworkStatus(
            this ServiceCollection services)
        {
            return services.AddUnityNetworkStatus(
                UnityNetworkStatusOptions.Default);
        }

        public static ServiceCollection AddUnityNetworkStatus(
            this ServiceCollection services,
            UnityNetworkStatusOptions options)
        {
            if (services == null)
            {
                throw new ArgumentNullException(nameof(services));
            }

            options.GetPollIntervalSeconds();

            services.AddSingleton<UnityNetworkStatus>(
                provider => new UnityNetworkStatus(
                    provider.GetRequiredService<IUnityLifecycle>(),
                    options));
            services.AddSingleton<INetworkStatus>(
                provider => provider.GetRequiredService<UnityNetworkStatus>());
            return services;
        }

        public static ServiceCollection AddUnityConnectivity(
            this ServiceCollection services,
            UnityConnectivityProbeOptions probeOptions,
            ConnectivityMonitorOptions monitorOptions = null)
        {
            if (services == null)
            {
                throw new ArgumentNullException(nameof(services));
            }

            if (probeOptions == null)
            {
                throw new ArgumentNullException(nameof(probeOptions));
            }

            monitorOptions =
                monitorOptions ?? ConnectivityMonitorOptions.Default;

            services.AddSingleton<UnityWebRequestConnectivityProbe>(
                provider => new UnityWebRequestConnectivityProbe(
                    provider.GetRequiredService<
                        IMainThreadDispatcher>(),
                    probeOptions));
            services.AddSingleton<IConnectivityProbe>(
                provider => provider.GetRequiredService<
                    UnityWebRequestConnectivityProbe>());
            services.AddSingleton<UnityConnectivityMonitor>(
                provider => new UnityConnectivityMonitor(
                    provider.GetRequiredService<INetworkStatus>(),
                    provider.GetRequiredService<IConnectivityProbe>(),
                    provider.GetRequiredService<IUnityLifecycle>(),
                    provider.GetRequiredService<
                        IMainThreadDispatcher>(),
                    monitorOptions));
            services.AddSingleton<IConnectivityMonitor>(
                provider => provider.GetRequiredService<
                    UnityConnectivityMonitor>());
            return services;
        }
    }
}
