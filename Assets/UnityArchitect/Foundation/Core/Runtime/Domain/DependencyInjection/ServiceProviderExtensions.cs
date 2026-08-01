using System;
using System.Collections.Generic;

namespace UnityArchitect.Core.DependencyInjection
{
    public static class ServiceProviderExtensions
    {
        public static TService GetService<TService>(
            this IServiceProvider provider)
            where TService : class
        {
            if (provider == null)
            {
                throw new ArgumentNullException(nameof(provider));
            }

            return provider.GetService(
                typeof(TService)) as TService;
        }

        public static TService GetRequiredService<TService>(
            this IServiceProvider provider)
            where TService : class
        {
            if (provider == null)
            {
                throw new ArgumentNullException(nameof(provider));
            }

            var service = provider.GetService<TService>();

            if (service == null)
            {
                throw new InvalidOperationException(
                    $"Required service '{typeof(TService).FullName}' is not registered.");
            }

            return service;
        }

        public static object GetRequiredService(
            this IServiceProvider provider,
            Type serviceType)
        {
            if (provider == null)
            {
                throw new ArgumentNullException(nameof(provider));
            }

            if (serviceType == null)
            {
                throw new ArgumentNullException(nameof(serviceType));
            }

            var service = provider.GetService(serviceType);

            if (service == null)
            {
                throw new InvalidOperationException(
                    $"Required service '{serviceType.FullName}' is not registered.");
            }

            return service;
        }

        public static IReadOnlyList<TService> GetServices<TService>(
            this IServiceProvider provider)
            where TService : class
        {
            if (provider == null)
            {
                throw new ArgumentNullException(nameof(provider));
            }

            object services =
                provider.GetService(
                    typeof(IReadOnlyList<TService>));

            return services as IReadOnlyList<TService>
                   ?? Array.Empty<TService>();
        }
    }
}
