using System;
using UnityArchitect.Core.DependencyInjection;

namespace UnityArchitect.Systems.Network
{
    public static class NetworkServiceCollectionExtensions
    {
        public static ServiceCollection AddNetworkServices(
            this ServiceCollection services)
        {
            if (services == null)
            {
                throw new ArgumentNullException(nameof(services));
            }

            services.AddSingleton<IRetryExecutor, RetryExecutor>();
            return services;
        }
    }
}
