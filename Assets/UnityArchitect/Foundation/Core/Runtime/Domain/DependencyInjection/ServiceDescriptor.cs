using System;

namespace UnityArchitect.Core.DependencyInjection
{
    internal sealed class ServiceDescriptor
    {
        public Type ServiceType { get; }

        public Type ImplementationType { get; }

        public Func<IServiceProvider, object> Factory { get; }

        public object Instance { get; }

        public ServiceLifetime Lifetime { get; }

        public bool IsCollection { get; }

        public ServiceDescriptor(
            Type serviceType,
            Type implementationType,
            ServiceLifetime lifetime,
            bool isCollection = false)
        {
            ServiceType = serviceType
                ?? throw new ArgumentNullException(nameof(serviceType));

            ImplementationType = implementationType
                ?? throw new ArgumentNullException(nameof(implementationType));

            Lifetime = lifetime;
            IsCollection = isCollection;
        }

        public ServiceDescriptor(
            Type serviceType,
            Func<IServiceProvider, object> factory,
            ServiceLifetime lifetime,
            bool isCollection = false)
        {
            ServiceType = serviceType
                ?? throw new ArgumentNullException(nameof(serviceType));

            Factory = factory
                ?? throw new ArgumentNullException(nameof(factory));

            Lifetime = lifetime;
            IsCollection = isCollection;
        }

        public ServiceDescriptor(
            Type serviceType,
            object instance,
            bool isCollection = false)
        {
            ServiceType = serviceType
                ?? throw new ArgumentNullException(nameof(serviceType));

            Instance = instance
                ?? throw new ArgumentNullException(nameof(instance));

            Lifetime = ServiceLifetime.Singleton;
            IsCollection = isCollection;
        }
    }
}
