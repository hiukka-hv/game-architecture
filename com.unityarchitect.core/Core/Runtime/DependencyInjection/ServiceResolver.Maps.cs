using System;
using System.Collections.Generic;

namespace UnityArchitect.Core.DependencyInjection
{
    internal sealed partial class ServiceResolver
    {
        private static Dictionary<Type, ServiceDescriptor> CreateDescriptorMap(IReadOnlyList<ServiceDescriptor> descriptors)
        {
            var result = new Dictionary<Type, ServiceDescriptor>(descriptors.Count);

            foreach (var descriptor in descriptors)
            {
                if (descriptor.IsCollection)
                {
                    continue;
                }

                result.Add(descriptor.ServiceType, descriptor);
            }

            return result;
        }

        private static Dictionary<Type, IReadOnlyList<ServiceDescriptor>> CreateCollectionDescriptorMap(
                IReadOnlyList<ServiceDescriptor> descriptors)
        {
            Dictionary<Type, List<ServiceDescriptor>> groups = new Dictionary<Type, List<ServiceDescriptor>>();

            foreach (ServiceDescriptor descriptor in descriptors)
            {
                if (!descriptor.IsCollection)
                {
                    continue;
                }

                if (!groups.TryGetValue(descriptor.ServiceType, out List<ServiceDescriptor> group))
                {
                    group = new List<ServiceDescriptor>();
                    groups.Add(descriptor.ServiceType, group);
                }

                group.Add(descriptor);
            }

            Dictionary<Type, IReadOnlyList<ServiceDescriptor>> result =
                new Dictionary<Type, IReadOnlyList<ServiceDescriptor>>(groups.Count);

            foreach (KeyValuePair<Type, List<ServiceDescriptor>> pair in groups)
            {
                result.Add(pair.Key, pair.Value);
            }

            return result;
        }

        private static Dictionary<ServiceDescriptor, object> CreateSingletonMap(IReadOnlyList<ServiceDescriptor> descriptors)
        {
            var result = new Dictionary<ServiceDescriptor, object>();

            foreach (var descriptor in descriptors)
            {
                if (descriptor.Instance == null)
                {
                    continue;
                }

                result.Add(descriptor, descriptor.Instance);
            }

            return result;
        }

        private static bool TryGetCollectionElementType(Type serviceType, out Type elementType)
        {
            elementType = null;

            if (!serviceType.IsGenericType)
            {
                return false;
            }

            Type definition = serviceType.GetGenericTypeDefinition();

            if (definition != typeof(IEnumerable<>) && definition != typeof(IReadOnlyCollection<>) && definition != typeof(IReadOnlyList<>))
            {
                return false;
            }

            elementType = serviceType.GetGenericArguments()[0];

            return true;
        }
    }
}
