using System;
using System.Collections.Generic;
using System.Reflection;

namespace UnityArchitect.Core.DependencyInjection
{
    internal sealed class ServiceResolver : IServiceResolver
    {
        private readonly Dictionary<Type, ServiceDescriptor> _descriptors;
        private readonly Dictionary<Type, object> _singletons;
        private readonly List<IDisposable> _ownedDisposables;
        private readonly ConstructorCache _constructorCache;
        private readonly ConstructorActivator _constructorActivator;
        private readonly object _syncRoot;

        private bool _disposed;

        internal ServiceResolver(
            IReadOnlyList<ServiceDescriptor> descriptors)
        {
            if (descriptors == null)
            {
                throw new ArgumentNullException(nameof(descriptors));
            }

            _descriptors = CreateDescriptorMap(descriptors);
            _singletons = CreateSingletonMap(descriptors);
            _ownedDisposables = new List<IDisposable>();
            _constructorCache = new ConstructorCache();
            _constructorActivator = new ConstructorActivator();
            _syncRoot = new object();
        }

        public object GetService(
            Type serviceType)
        {
            return ResolveWithContext(
                serviceType,
                new ResolutionContext());
        }

        public bool TryGetService(
            Type serviceType,
            out object service)
        {
            service = GetService(serviceType);

            return service != null;
        }

        private object ResolveWithContext(
            Type serviceType,
            ResolutionContext context)
        {
            if (serviceType == null)
            {
                throw new ArgumentNullException(nameof(serviceType));
            }

            lock (_syncRoot)
            {
                ThrowIfDisposed();

                return TryResolve(
                    serviceType,
                    context);
            }
        }

        private object TryResolve(
            Type serviceType,
            ResolutionContext context)
        {
            if (!_descriptors.TryGetValue(
                    serviceType,
                    out var descriptor))
            {
                return null;
            }

            if (descriptor.Lifetime == ServiceLifetime.Singleton &&
                _singletons.TryGetValue(
                    serviceType,
                    out var singleton))
            {
                return singleton;
            }

            context.Enter(serviceType);

            try
            {
                var instance = CreateInstance(
                    descriptor,
                    context);

                if (descriptor.Lifetime == ServiceLifetime.Singleton)
                {
                    _singletons.Add(
                        serviceType,
                        instance);

                    TrackOwnedDisposable(instance);
                }

                return instance;
            }
            finally
            {
                context.Exit(serviceType);
            }
        }

        private object ResolveRequired(
            Type serviceType,
            ResolutionContext context)
        {
            var service = TryResolve(
                serviceType,
                context);

            if (service == null)
            {
                throw new InvalidOperationException(
                    $"Required service '{serviceType.FullName}' is not registered.");
            }

            return service;
        }

        private object CreateInstance(
            ServiceDescriptor descriptor,
            ResolutionContext context)
        {
            if (descriptor.Instance != null)
            {
                return descriptor.Instance;
            }

            if (descriptor.Factory != null)
            {
                return CreateFromFactory(
                    descriptor,
                    context);
            }

            return CreateFromImplementation(
                descriptor,
                context);
        }

        private object CreateFromFactory(
            ServiceDescriptor descriptor,
            ResolutionContext context)
        {
            var provider = new ContextualServiceProvider(
                this,
                context);

            var instance = descriptor.Factory(provider);

            if (instance == null)
            {
                throw new InvalidOperationException(
                    $"Factory for service '{descriptor.ServiceType.FullName}' returned null.");
            }

            if (!descriptor.ServiceType.IsInstanceOfType(instance))
            {
                throw new InvalidOperationException(
                    $"Factory for service '{descriptor.ServiceType.FullName}' returned " +
                    $"an incompatible instance of type '{instance.GetType().FullName}'.");
            }

            return instance;
        }

        private object CreateFromImplementation(
            ServiceDescriptor descriptor,
            ResolutionContext context)
        {
            var constructor = _constructorCache.Get(
                descriptor.ImplementationType);

            var arguments = ResolveArguments(
                descriptor.ImplementationType,
                constructor.GetParameters(),
                context);

            return _constructorActivator.Activate(
                constructor,
                arguments);
        }

        private object[] ResolveArguments(
            Type implementationType,
            ParameterInfo[] parameters,
            ResolutionContext context)
        {
            if (parameters.Length == 0)
            {
                return Array.Empty<object>();
            }

            var arguments = new object[parameters.Length];

            for (var index = 0; index < parameters.Length; index++)
            {
                var parameterType = parameters[index].ParameterType;

                try
                {
                    arguments[index] = ResolveRequired(
                        parameterType,
                        context);
                }
                catch (InvalidOperationException exception)
                {
                    throw new InvalidOperationException(
                        $"Unable to resolve dependency '{parameterType.FullName}' " +
                        $"required by '{implementationType.FullName}'.",
                        exception);
                }
            }

            return arguments;
        }

        private static Dictionary<Type, ServiceDescriptor> CreateDescriptorMap(
            IReadOnlyList<ServiceDescriptor> descriptors)
        {
            var result = new Dictionary<Type, ServiceDescriptor>(
                descriptors.Count);

            foreach (var descriptor in descriptors)
            {
                result.Add(
                    descriptor.ServiceType,
                    descriptor);
            }

            return result;
        }

        private static Dictionary<Type, object> CreateSingletonMap(
            IReadOnlyList<ServiceDescriptor> descriptors)
        {
            var result = new Dictionary<Type, object>();

            foreach (var descriptor in descriptors)
            {
                if (descriptor.Instance == null)
                {
                    continue;
                }

                result.Add(
                    descriptor.ServiceType,
                    descriptor.Instance);
            }

            return result;
        }

        private void TrackOwnedDisposable(
            object instance)
        {
            if (!(instance is IDisposable disposable))
            {
                return;
            }

            for (int index = 0;
                 index < _ownedDisposables.Count;
                 index++)
            {
                if (ReferenceEquals(
                        _ownedDisposables[index],
                        disposable))
                {
                    return;
                }
            }

            _ownedDisposables.Add(disposable);
        }

        public void Dispose()
        {
            List<Exception> exceptions = null;

            lock (_syncRoot)
            {
                if (_disposed)
                {
                    return;
                }

                _disposed = true;

                for (int index = _ownedDisposables.Count - 1;
                     index >= 0;
                     index--)
                {
                    try
                    {
                        _ownedDisposables[index].Dispose();
                    }
                    catch (Exception exception)
                    {
                        if (exceptions == null)
                        {
                            exceptions = new List<Exception>();
                        }

                        exceptions.Add(exception);
                    }
                }

                _ownedDisposables.Clear();
                _singletons.Clear();
                _descriptors.Clear();
            }

            if (exceptions != null)
            {
                throw new AggregateException(
                    "One or more application services failed during disposal.",
                    exceptions);
            }
        }

        private void ThrowIfDisposed()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(
                    nameof(ServiceResolver));
            }
        }

        private sealed class ContextualServiceProvider : IServiceProvider
        {
            private readonly ServiceResolver _provider;
            private readonly ResolutionContext _context;

            public ContextualServiceProvider(
                ServiceResolver provider,
                ResolutionContext context)
            {
                _provider = provider
                    ?? throw new ArgumentNullException(nameof(provider));

                _context = context
                    ?? throw new ArgumentNullException(nameof(context));
            }

            public object GetService(
                Type serviceType)
            {
                if (serviceType == null)
                {
                    throw new ArgumentNullException(nameof(serviceType));
                }

                return _provider.ResolveWithContext(
                    serviceType,
                    _context);
            }
        }
    }
}
