using System;

namespace UnityArchitect.Core.DependencyInjection
{
    public static class ServiceCollectionExtensions
    {
        public static ServiceCollection AddSingleton<TService, TImplementation>(
            this ServiceCollection services)
            where TImplementation : class, TService
        {
            return AddType(
                services,
                typeof(TService),
                typeof(TImplementation),
                ServiceLifetime.Singleton);
        }

        public static ServiceCollection AddSingleton<TImplementation>(
            this ServiceCollection services)
            where TImplementation : class
        {
            return AddType(
                services,
                typeof(TImplementation),
                typeof(TImplementation),
                ServiceLifetime.Singleton);
        }

        public static ServiceCollection AddSingleton<TService>(
            this ServiceCollection services,
            TService instance)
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

            services.Add(
                new ServiceDescriptor(
                    typeof(TService),
                    instance));

            return services;
        }

        public static ServiceCollection AddSingleton<TService>(
            this ServiceCollection services,
            Func<IServiceProvider, TService> factory)
            where TService : class
        {
            if (factory == null)
            {
                throw new ArgumentNullException(nameof(factory));
            }

            return AddFactory(
                services,
                typeof(TService),
                provider => factory(provider),
                ServiceLifetime.Singleton);
        }

        public static ServiceCollection AddTransient<TService, TImplementation>(
            this ServiceCollection services)
            where TImplementation : class, TService
        {
            return AddType(
                services,
                typeof(TService),
                typeof(TImplementation),
                ServiceLifetime.Transient);
        }

        public static ServiceCollection AddTransient<TImplementation>(
            this ServiceCollection services)
            where TImplementation : class
        {
            return AddType(
                services,
                typeof(TImplementation),
                typeof(TImplementation),
                ServiceLifetime.Transient);
        }

        public static ServiceCollection AddTransient<TService>(
            this ServiceCollection services,
            Func<IServiceProvider, TService> factory)
            where TService : class
        {
            if (factory == null)
            {
                throw new ArgumentNullException(nameof(factory));
            }

            return AddFactory(
                services,
                typeof(TService),
                provider => factory(provider),
                ServiceLifetime.Transient);
        }

        internal static ServiceCollection AddSingleton(
            this ServiceCollection services,
            Type serviceType,
            Type implementationType)
        {
            return AddType(
                services,
                serviceType,
                implementationType,
                ServiceLifetime.Singleton);
        }

        private static ServiceCollection AddType(
            ServiceCollection services,
            Type serviceType,
            Type implementationType,
            ServiceLifetime lifetime)
        {
            if (services == null)
            {
                throw new ArgumentNullException(nameof(services));
            }

            if (serviceType == null)
            {
                throw new ArgumentNullException(nameof(serviceType));
            }

            if (implementationType == null)
            {
                throw new ArgumentNullException(nameof(implementationType));
            }

            if (!serviceType.IsAssignableFrom(implementationType))
            {
                throw new ArgumentException(
                    $"Type '{implementationType.FullName}' is not assignable to " +
                    $"service type '{serviceType.FullName}'.",
                    nameof(implementationType));
            }

            if (implementationType.IsAbstract ||
                implementationType.IsInterface)
            {
                throw new ArgumentException(
                    $"Implementation type '{implementationType.FullName}' must be concrete.",
                    nameof(implementationType));
            }

            services.Add(
                new ServiceDescriptor(
                    serviceType,
                    implementationType,
                    lifetime));

            return services;
        }

        private static ServiceCollection AddFactory(
            ServiceCollection services,
            Type serviceType,
            Func<IServiceProvider, object> factory,
            ServiceLifetime lifetime)
        {
            if (services == null)
            {
                throw new ArgumentNullException(nameof(services));
            }

            if (serviceType == null)
            {
                throw new ArgumentNullException(nameof(serviceType));
            }

            if (factory == null)
            {
                throw new ArgumentNullException(nameof(factory));
            }

            services.Add(
                new ServiceDescriptor(
                    serviceType,
                    factory,
                    lifetime));

            return services;
        }
    }
}