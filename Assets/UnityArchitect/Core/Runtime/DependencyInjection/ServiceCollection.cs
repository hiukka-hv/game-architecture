using System;
using System.Collections.Generic;

namespace UnityArchitect.Core.DependencyInjection
{
    public sealed class ServiceCollection
    {
        private readonly List<ServiceDescriptor> _descriptors;
        private readonly HashSet<Type> _serviceTypes;

        private bool _built;

        public ServiceCollection()
        {
            _descriptors = new List<ServiceDescriptor>();
            _serviceTypes = new HashSet<Type>();
        }

        internal void Add(
            ServiceDescriptor descriptor)
        {
            EnsureNotBuilt();

            if (descriptor == null)
            {
                throw new ArgumentNullException(nameof(descriptor));
            }

            if (!_serviceTypes.Add(descriptor.ServiceType))
            {
                throw new InvalidOperationException(
                    $"Service '{descriptor.ServiceType.FullName}' is already registered.");
            }

            _descriptors.Add(descriptor);
        }

        internal IServiceResolver Build()
        {
            EnsureNotBuilt();

            _built = true;

            return new ServiceResolver(_descriptors);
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
