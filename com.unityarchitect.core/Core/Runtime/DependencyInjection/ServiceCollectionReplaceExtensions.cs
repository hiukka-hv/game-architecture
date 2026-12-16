using System;

namespace UnityArchitect.Core.DependencyInjection
{
    /// <summary>
    /// Replaces the single registration of a service with a singleton of the caller's own. Use it to change a
    /// service another installer registered; the service must already be registered, and can be replaced once.
    /// </summary>
    public static class ServiceCollectionReplaceExtensions
    {
        public static ServiceCollection ReplaceSingleton<TService, TImplementation>(this ServiceCollection services)
            where TImplementation : class, TService
        {
            if (services == null)
            {
                throw new ArgumentNullException(nameof(services));
            }

            if (typeof(TImplementation).IsAbstract)
            {
                throw new ArgumentException(
                    $"Implementation type '{typeof(TImplementation).FullName}' must be concrete.",
                    nameof(TImplementation));
            }

            services.Replace(new ServiceDescriptor(typeof(TService), typeof(TImplementation), ServiceLifetime.Singleton));
            return services;
        }

        public static ServiceCollection ReplaceSingleton<TService>(this ServiceCollection services, TService instance)
            where TService : class
        {
            if (services == null)
            {
                throw new ArgumentNullException(nameof(services));
            }

            if (instance == null)
            {
                throw new ArgumentNullException(nameof(instance));
            }

            services.Replace(new ServiceDescriptor(typeof(TService), instance));
            return services;
        }

        public static ServiceCollection ReplaceSingleton<TService>(
            this ServiceCollection services,
            Func<IServiceProvider, TService> factory)
            where TService : class
        {
            if (services == null)
            {
                throw new ArgumentNullException(nameof(services));
            }

            if (factory == null)
            {
                throw new ArgumentNullException(nameof(factory));
            }

            services.Replace(new ServiceDescriptor(
                typeof(TService), provider => factory(provider), ServiceLifetime.Singleton, false, factory));
            return services;
        }
    }
}
