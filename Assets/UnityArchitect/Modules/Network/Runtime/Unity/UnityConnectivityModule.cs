using System;
using System.Collections.Generic;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Core.Modules;
using UnityArchitect.Platforms.Unity.Threading;
using UnityArchitect.Systems.Network;

namespace UnityArchitect.Platforms.Unity.Network
{
    public sealed class UnityConnectivityModule : IModule
    {
        private static readonly IReadOnlyList<Type> ModuleDependencies =
            new[]
            {
                typeof(NetworkModule),
                typeof(UnityNetworkModule),
                typeof(UnityMainThreadModule)
            };

        private readonly UnityConnectivityProbeOptions _probeOptions;
        private readonly ConnectivityMonitorOptions _monitorOptions;

        public IReadOnlyList<Type> Dependencies =>
            ModuleDependencies;

        public UnityConnectivityModule(
            UnityConnectivityProbeOptions probeOptions)
            : this(
                probeOptions,
                ConnectivityMonitorOptions.Default)
        {
        }

        public UnityConnectivityModule(
            UnityConnectivityProbeOptions probeOptions,
            ConnectivityMonitorOptions monitorOptions)
        {
            _probeOptions = probeOptions
                ?? throw new ArgumentNullException(nameof(probeOptions));
            _monitorOptions = monitorOptions
                ?? throw new ArgumentNullException(nameof(monitorOptions));
        }

        public void ConfigureServices(ServiceCollection services)
        {
            if (services == null)
            {
                throw new ArgumentNullException(nameof(services));
            }

            services.AddUnityConnectivity(
                _probeOptions,
                _monitorOptions);
            services.AddSingletonToCollection<
                IApplicationCompositionValidator,
                ConnectivityCompositionValidator>();
        }
    }

    internal sealed class ConnectivityCompositionValidator :
        IApplicationCompositionValidator
    {
        // Resolving the monitor here creates it during application
        // construction, so its network and lifecycle subscriptions and the
        // first probe start with the application rather than on first use.
        public ConnectivityCompositionValidator(
            IConnectivityMonitor monitor)
        {
            _ = monitor
                ?? throw new ArgumentNullException(nameof(monitor));
        }

        public void Validate()
        {
        }
    }
}
