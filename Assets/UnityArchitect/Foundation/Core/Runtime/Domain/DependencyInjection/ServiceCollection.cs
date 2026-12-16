using System;
using System.Collections.Generic;

namespace UnityArchitect.Core.DependencyInjection
{
    /// <summary>
    /// Mutable registration list for one application or child scope. Registrations are validated
    /// when added and the collection can be built exactly once.
    /// </summary>
    /// <remarks>
    /// Single and collection registrations of the same service type are mutually exclusive.
    /// Transient registrations must not be <see cref="IDisposable"/>: transient instances belong to
    /// their caller, so the container rejects them instead of retaining them until disposal.
    /// </remarks>
    public sealed class ServiceCollection
    {
        private readonly List<ServiceDescriptor> _descriptors;
        private readonly HashSet<Type> _serviceTypes;
        private readonly HashSet<Type> _collectionServiceTypes;
        private readonly HashSet<Type> _replacedServiceTypes;

        private bool _built;

        public ServiceCollection()
        {
            _descriptors = new List<ServiceDescriptor>();
            _serviceTypes = new HashSet<Type>();
            _collectionServiceTypes = new HashSet<Type>();
            _replacedServiceTypes = new HashSet<Type>();
        }

        internal void Add(ServiceDescriptor descriptor)
        {
            EnsureNotBuilt();

            if (descriptor == null)
            {
                throw new ArgumentNullException(nameof(descriptor));
            }

            if (descriptor.IsCollection)
            {
                throw new ArgumentException("Collection descriptor must be added through collection registration.", nameof(descriptor));
            }

            if (_collectionServiceTypes.Contains(descriptor.ServiceType))
            {
                throw new InvalidOperationException(
                    $"Service '{descriptor.ServiceType.FullName}' is already " +
                    "registered as a collection service.");
            }

            if (!_serviceTypes.Add(descriptor.ServiceType))
            {
                throw new InvalidOperationException($"Service '{descriptor.ServiceType.FullName}' is already registered.");
            }

            _descriptors.Add(descriptor);
        }

        /// <summary>
        /// Puts <paramref name="descriptor"/> in place of the single registration of its service type. The service
        /// must already be registered, and only once replaced: two replacements of one service compete.
        /// </summary>
        internal void Replace(ServiceDescriptor descriptor)
        {
            EnsureNotBuilt();

            if (descriptor == null)
            {
                throw new ArgumentNullException(nameof(descriptor));
            }

            if (descriptor.IsCollection || _collectionServiceTypes.Contains(descriptor.ServiceType))
            {
                throw new InvalidOperationException(
                    $"Collection service '{descriptor.ServiceType.FullName}' cannot be replaced; add to it instead.");
            }

            int index = _descriptors.FindIndex(existing => existing.ServiceType == descriptor.ServiceType);
            if (index < 0)
            {
                throw new InvalidOperationException(
                    $"Service '{descriptor.ServiceType.FullName}' is not registered, so there is nothing to replace.");
            }

            if (!_replacedServiceTypes.Add(descriptor.ServiceType))
            {
                throw new InvalidOperationException(
                    $"Service '{descriptor.ServiceType.FullName}' is already replaced; only one replacement is allowed.");
            }

            _descriptors[index] = descriptor;
        }

        internal void AddCollection(ServiceDescriptor descriptor)
        {
            EnsureNotBuilt();

            if (descriptor == null)
            {
                throw new ArgumentNullException(nameof(descriptor));
            }

            if (!descriptor.IsCollection)
            {
                throw new ArgumentException("Collection registration requires a collection descriptor.", nameof(descriptor));
            }

            if (_serviceTypes.Contains(descriptor.ServiceType))
            {
                throw new InvalidOperationException(
                    $"Service '{descriptor.ServiceType.FullName}' is already " +
                    "registered as a single service.");
            }

            if (ContainsEquivalentCollectionDescriptor(descriptor))
            {
                throw new InvalidOperationException(
                    $"Collection service '{descriptor.ServiceType.FullName}' " +
                    "already contains the same registration.");
            }

            _collectionServiceTypes.Add(descriptor.ServiceType);

            _descriptors.Add(descriptor);
        }

        private bool ContainsEquivalentCollectionDescriptor(ServiceDescriptor candidate)
        {
            for (int index = 0; index < _descriptors.Count; index++)
            {
                ServiceDescriptor existing = _descriptors[index];

                if (!existing.IsCollection || existing.ServiceType != candidate.ServiceType)
                {
                    continue;
                }

                if (existing.ImplementationType != null && existing.ImplementationType == candidate.ImplementationType)
                {
                    return true;
                }

                if (existing.Instance != null && ReferenceEquals(existing.Instance, candidate.Instance))
                {
                    return true;
                }

                if (existing.FactoryIdentity != null && existing.FactoryIdentity.Equals(candidate.FactoryIdentity))
                {
                    return true;
                }
            }

            return false;
        }

        internal IServiceResolver Build(IServiceProvider parentProvider = null)
        {
            EnsureNotBuilt();

            _built = true;

            return new ServiceResolver(_descriptors, parentProvider);
        }

        public IServiceScope BuildScope(IServiceProvider parentProvider)
        {
            if (parentProvider == null)
            {
                throw new ArgumentNullException(nameof(parentProvider));
            }

            return Build(parentProvider);
        }

        /// <summary>
        /// Returns whether at least one collection element is registered for
        /// <typeparamref name="TService"/>. Valid only before the collection is built.
        /// </summary>
        public bool ContainsCollection<TService>()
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
                throw new InvalidOperationException("Service collection has already been built.");
            }
        }
    }
}
