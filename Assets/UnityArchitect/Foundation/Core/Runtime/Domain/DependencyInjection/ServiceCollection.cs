using System;
using System.Collections.Generic;

namespace UnityArchitect.Core.DependencyInjection
{
    public sealed class ServiceCollection
    {
        private readonly List<ServiceDescriptor> _descriptors;
        private readonly HashSet<Type> _serviceTypes;
        private readonly HashSet<Type> _collectionServiceTypes;

        private bool _built;

        public ServiceCollection()
        {
            _descriptors = new List<ServiceDescriptor>();
            _serviceTypes = new HashSet<Type>();
            _collectionServiceTypes = new HashSet<Type>();
        }

        internal void Add(
            ServiceDescriptor descriptor)
        {
            EnsureNotBuilt();

            if (descriptor == null)
            {
                throw new ArgumentNullException(nameof(descriptor));
            }

            if (descriptor.IsCollection)
            {
                throw new ArgumentException(
                    "Collection descriptor must be added through collection registration.",
                    nameof(descriptor));
            }

            if (_collectionServiceTypes.Contains(
                    descriptor.ServiceType))
            {
                throw new InvalidOperationException(
                    $"Service '{descriptor.ServiceType.FullName}' is already " +
                    "registered as a collection service.");
            }

            if (!_serviceTypes.Add(descriptor.ServiceType))
            {
                throw new InvalidOperationException(
                    $"Service '{descriptor.ServiceType.FullName}' is already registered.");
            }

            _descriptors.Add(descriptor);
        }

        internal void AddCollection(
            ServiceDescriptor descriptor)
        {
            EnsureNotBuilt();

            if (descriptor == null)
            {
                throw new ArgumentNullException(nameof(descriptor));
            }

            if (!descriptor.IsCollection)
            {
                throw new ArgumentException(
                    "Collection registration requires a collection descriptor.",
                    nameof(descriptor));
            }

            if (_serviceTypes.Contains(
                    descriptor.ServiceType))
            {
                throw new InvalidOperationException(
                    $"Service '{descriptor.ServiceType.FullName}' is already " +
                    "registered as a single service.");
            }

            if (ContainsEquivalentCollectionDescriptor(
                    descriptor))
            {
                throw new InvalidOperationException(
                    $"Collection service '{descriptor.ServiceType.FullName}' " +
                    "already contains the same registration.");
            }

            _collectionServiceTypes.Add(
                descriptor.ServiceType);

            _descriptors.Add(descriptor);
        }

        private bool ContainsEquivalentCollectionDescriptor(
            ServiceDescriptor candidate)
        {
            for (int index = 0;
                 index < _descriptors.Count;
                 index++)
            {
                ServiceDescriptor existing =
                    _descriptors[index];

                if (!existing.IsCollection ||
                    existing.ServiceType != candidate.ServiceType)
                {
                    continue;
                }

                if (existing.ImplementationType != null &&
                    existing.ImplementationType ==
                    candidate.ImplementationType)
                {
                    return true;
                }

                if (existing.Instance != null &&
                    ReferenceEquals(
                        existing.Instance,
                        candidate.Instance))
                {
                    return true;
                }

                if (existing.Factory != null &&
                    existing.Factory.Equals(
                        candidate.Factory))
                {
                    return true;
                }
            }

            return false;
        }

        internal IServiceResolver Build(
            IServiceProvider parentProvider = null)
        {
            EnsureNotBuilt();

            _built = true;

            return new ServiceResolver(
                _descriptors,
                parentProvider);
        }

        internal bool ContainsCollection<TService>()
            where TService : class
        {
            EnsureNotBuilt();
            return _collectionServiceTypes.Contains(typeof(TService));
        }

        internal void Seal()
        {
            _built = true;
        }

        private void EnsureNotBuilt()
        {
            if (_built)
            {
                throw new InvalidOperationException(
                    "Service collection has already been built.");
            }
        }
    }
}
