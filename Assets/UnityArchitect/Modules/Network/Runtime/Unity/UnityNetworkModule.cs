using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Core.Modules;
using UnityArchitect.Platforms.Unity.Lifecycle;
using UnityArchitect.Platforms.Unity.Threading;
using UnityArchitect.Systems.Network;

[assembly: InternalsVisibleTo(
    "UnityArchitect.Systems.Network.Tests")]

namespace UnityArchitect.Platforms.Unity.Network
{
    public sealed class UnityNetworkModule : IModule
    {
        private static readonly IReadOnlyList<Type> NoDependencies =
            Array.Empty<Type>();

        private static readonly IReadOnlyList<Type>
            LocalInterfaceDependencies =
            new[]
            {
                typeof(NetworkModule),
                typeof(UnityLifecycleModule)
            };

        private static readonly IReadOnlyList<Type>
            ConfiguredLocalInterfaceDependencies =
            new[]
            {
                typeof(UnityLifecycleModule)
            };

        private static readonly IReadOnlyList<Type>
            ConfiguredBackendConnectivityDependencies =
            new[]
            {
                typeof(UnityLifecycleModule),
                typeof(UnityMainThreadModule)
            };

        private readonly UnityNetworkConfig _config;

        public IReadOnlyList<Type> Dependencies
        {
            get
            {
                if (_config == null)
                {
                    return LocalInterfaceDependencies;
                }

                switch (_config.Mode)
                {
                    case UnityNetworkMode.Disabled:
                        return NoDependencies;
                    case UnityNetworkMode.LocalInterface:
                        return ConfiguredLocalInterfaceDependencies;
                    case UnityNetworkMode.BackendConnectivity:
                        return ConfiguredBackendConnectivityDependencies;
                    default:
                        _config.Validate();
                        return NoDependencies;
                }
            }
        }

        public UnityNetworkModule()
        {
        }

        public UnityNetworkModule(UnityNetworkConfig config)
        {
            _config = config
                ?? throw new ArgumentNullException(nameof(config));
        }

        public void ConfigureServices(ServiceCollection services)
        {
            if (services == null)
            {
                throw new ArgumentNullException(nameof(services));
            }

            if (_config == null)
            {
                services.AddUnityNetworkStatus();
                return;
            }

            _config.Validate();

            if (_config.Mode == UnityNetworkMode.Disabled)
            {
                return;
            }

            services.AddNetworkServices();
            services.AddUnityNetworkStatus(
                _config.CreateStatusOptions());

            if (_config.Mode !=
                UnityNetworkMode.BackendConnectivity)
            {
                return;
            }

            services.AddUnityConnectivity(
                _config.CreateProbeOptions(),
                _config.CreateMonitorOptions());
            services.AddSingletonToCollection<
                IApplicationCompositionValidator,
                ConnectivityCompositionValidator>();
        }
    }
}
