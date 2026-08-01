using System;
using System.Collections.Generic;
using System.Reflection;

namespace UnityArchitect.Core.DependencyInjection
{
    internal sealed class ConstructorCache
    {
        private readonly Dictionary<Type, ConstructorInfo> _constructors;

        public ConstructorCache()
        {
            _constructors = new Dictionary<Type, ConstructorInfo>();
        }

        public ConstructorInfo Get(
            Type implementationType)
        {
            if (implementationType == null)
            {
                throw new ArgumentNullException(nameof(implementationType));
            }

            if (_constructors.TryGetValue(
                    implementationType,
                    out var constructor))
            {
                return constructor;
            }

            constructor = FindConstructor(implementationType);

            _constructors.Add(
                implementationType,
                constructor);

            return constructor;
        }

        private static ConstructorInfo FindConstructor(
            Type implementationType)
        {
            var constructors = implementationType.GetConstructors();

            if (constructors.Length == 0)
            {
                throw new InvalidOperationException(
                    $"Type '{implementationType.FullName}' does not have a public constructor.");
            }

            if (constructors.Length > 1)
            {
                throw new InvalidOperationException(
                    $"Type '{implementationType.FullName}' has multiple public constructors. " +
                    "Exactly one public constructor is required.");
            }

            return constructors[0];
        }
    }
}