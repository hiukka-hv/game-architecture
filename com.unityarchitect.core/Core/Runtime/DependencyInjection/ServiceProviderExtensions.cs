using System;
using System.Collections.Generic;

namespace UnityArchitect.Core.DependencyInjection
{
    /// <summary>Typed resolution helpers; the Required forms throw when a service is not registered.</summary>
    public static class ServiceProviderExtensions
    {
        public static TService GetService<TService>(this IServiceProvider provider)
            where TService : class
        {
            if (provider == null)
            {
                throw new ArgumentNullException(nameof(provider));
            }

            return provider.GetService(typeof(TService)) as TService;
        }

        public static TService GetRequiredService<TService>(this IServiceProvider provider)
            where TService : class
        {
            if (provider == null)
            {
                throw new ArgumentNullException(nameof(provider));
            }

            var service = provider.GetService<TService>();

            if (service == null)
            {
                throw new InvalidOperationException($"Required service '{typeof(TService).FullName}' is not registered.");
            }

            return service;
        }

        public static object GetRequiredService(this IServiceProvider provider, Type serviceType)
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
                throw new InvalidOperationException($"Required service '{serviceType.FullName}' is not registered.");
            }

            return service;
        }

        /// <summary>
        /// Every <typeparamref name="TService"/> registered with <c>AddSingletonToCollection</c> in this scope and in
        /// all its parent scopes, this scope's first. <see cref="GetServices{TService}"/> stops at the nearest scope
        /// that registers any; use this where features in the application scope extend a scene scope's list.
        /// </summary>
        public static IReadOnlyList<TService> GetServicesFromAllScopes<TService>(this IServiceProvider provider)
            where TService : class
        {
            if (provider == null)
            {
                throw new ArgumentNullException(nameof(provider));
            }

            if (provider.GetService(typeof(AllScopesCollection<TService>)) is AllScopesCollection<TService> all)
            {
                return all.Typed;
            }

            return provider.GetServices<TService>();
        }

        public static IReadOnlyList<TService> GetServices<TService>(this IServiceProvider provider)
            where TService : class
        {
            if (provider == null)
            {
                throw new ArgumentNullException(nameof(provider));
            }

            object services = provider.GetService(typeof(IReadOnlyList<TService>));

            return services as IReadOnlyList<TService>
                   ?? Array.Empty<TService>();
        }
    }
}
