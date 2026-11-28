using System;
using System.Collections.Generic;
using System.Reflection;

namespace UnityArchitect.Core.DependencyInjection
{
    /// <summary>
    /// Resolves services and owns the disposables it creates.
    /// </summary>
    /// <remarks>
    /// All resolution runs under one lock, and factories execute while that lock
    /// is held. A factory must not block on another thread that resolves services,
    /// and must not wait for Unity main-thread work. Owned disposables are disposed
    /// in reverse creation order. Instances registered directly are not owned and
    /// are not disposed by this resolver.
    /// </remarks>
    internal sealed class ServiceResolver : IServiceResolver
    {
        private readonly Dictionary<Type, ServiceDescriptor> _descriptors;
        private readonly Dictionary<
            Type,
            IReadOnlyList<ServiceDescriptor>>
            _collectionDescriptors;
        private readonly Dictionary<ServiceDescriptor, object> _singletons;
        private readonly List<IDisposable> _ownedDisposables;
        private readonly List<ServiceDescriptor> _createdSingletons;
        private readonly IServiceProvider _parentProvider;
        private readonly ConstructorCache _constructorCache;
        private readonly ConstructorActivator _constructorActivator;
        private readonly object _syncRoot;

        private bool _disposed;

        internal ServiceResolver(
            IReadOnlyList<ServiceDescriptor> descriptors,
            IServiceProvider parentProvider = null)
        {
            if (descriptors == null)
            {
                throw new ArgumentNullException(nameof(descriptors));
            }

            _descriptors = CreateDescriptorMap(descriptors);
            _collectionDescriptors =
                CreateCollectionDescriptorMap(descriptors);
            _singletons = CreateSingletonMap(descriptors);
            _ownedDisposables = new List<IDisposable>();
            _createdSingletons = new List<ServiceDescriptor>();
            _parentProvider = parentProvider;
            _constructorCache = new ConstructorCache();
            _constructorActivator = new ConstructorActivator();
            _syncRoot = new object();
        }

        public object GetService(
            Type serviceType)
        {
            return ResolveRoot(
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

        private object ResolveRoot(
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

                int ownershipStartIndex = _ownedDisposables.Count;
                int singletonStartIndex = _createdSingletons.Count;

                try
                {
                    return TryResolve(
                        serviceType,
                        context);
                }
                catch (Exception exception)
                {
                    RollbackFailedResolution(
                        ownershipStartIndex,
                        singletonStartIndex,
                        exception);
                    throw;
                }
            }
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
            if (serviceType == typeof(IServiceProvider) ||
                serviceType == typeof(IServiceResolver))
            {
                return this;
            }

            if (_descriptors.TryGetValue(
                    serviceType,
                    out ServiceDescriptor descriptor))
            {
                return ResolveDescriptor(
                    descriptor,
                    serviceType,
                    context);
            }

            if (TryGetCollectionElementType(
                    serviceType,
                    out Type elementType) &&
                _collectionDescriptors.ContainsKey(elementType))
            {
                return ResolveCollection(
                    serviceType,
                    elementType,
                    context);
            }

            return _parentProvider?.GetService(serviceType);
        }

        private object ResolveDescriptor(
            ServiceDescriptor descriptor,
            Type resolutionType,
            ResolutionContext context)
        {
            if (descriptor.Lifetime == ServiceLifetime.Singleton &&
                _singletons.TryGetValue(
                    descriptor,
                    out var singleton))
            {
                return singleton;
            }

            context.Enter(resolutionType);

            try
            {
                var instance = CreateInstance(
                    descriptor,
                    context);

                // Transient instances belong to their caller; retaining them here would grow
                // without bound for the resolver's whole lifetime.
                if (descriptor.Lifetime == ServiceLifetime.Transient &&
                    instance is IDisposable)
                {
                    throw new InvalidOperationException(
                        $"Transient factory for service '{descriptor.ServiceType.FullName}' " +
                        $"returned disposable '{instance.GetType().FullName}'. Register it as a " +
                        "singleton, or resolve a factory service and dispose created instances.");
                }

                if (descriptor.Lifetime == ServiceLifetime.Singleton)
                {
                    _singletons.Add(
                        descriptor,
                        instance);
                    _createdSingletons.Add(descriptor);
                }

                TrackOwnedDisposable(instance);

                return instance;
            }
            finally
            {
                context.Exit(resolutionType);
            }
        }

        private object ResolveCollection(
            Type collectionType,
            Type elementType,
            ResolutionContext context)
        {
            context.Enter(collectionType);

            try
            {
                if (!_collectionDescriptors.TryGetValue(
                        elementType,
                        out IReadOnlyList<ServiceDescriptor> descriptors))
                {
                    return Array.CreateInstance(
                        elementType,
                        0);
                }

                Array result =
                    Array.CreateInstance(
                        elementType,
                        descriptors.Count);

                for (int index = 0;
                     index < descriptors.Count;
                     index++)
                {
                    object instance =
                        ResolveDescriptor(
                            descriptors[index],
                            elementType,
                            context);

                    result.SetValue(
                        instance,
                        index);
                }

                return result;
            }
            finally
            {
                context.Exit(collectionType);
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
            ContextualServiceProvider provider =
                new ContextualServiceProvider(
                this,
                context);

            object instance;

            try
            {
                instance = descriptor.Factory(provider);
            }
            catch (Exception exception)
            {
                throw new InvalidOperationException(
                    $"Factory for service " +
                    $"'{descriptor.ServiceType.FullName}' failed.",
                    exception);
            }
            finally
            {
                provider.ReleaseResolutionContext();
            }

            ValidateFactoryResult(descriptor, instance);

            return instance;
        }

        private static void ValidateFactoryResult(
            ServiceDescriptor descriptor,
            object instance)
        {
            if (instance == null)
            {
                throw new InvalidOperationException(
                    $"Factory for service " +
                    $"'{descriptor.ServiceType.FullName}' returned null.");
            }

            if (descriptor.ServiceType.IsInstanceOfType(instance))
            {
                return;
            }

            if (instance is IDisposable disposable)
            {
                disposable.Dispose();
            }

            throw new InvalidOperationException(
                $"Factory for service '{descriptor.ServiceType.FullName}' " +
                $"returned an incompatible instance of type " +
                $"'{instance.GetType().FullName}'.");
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
                if (descriptor.IsCollection)
                {
                    continue;
                }

                result.Add(
                    descriptor.ServiceType,
                    descriptor);
            }

            return result;
        }

        private static Dictionary<
            Type,
            IReadOnlyList<ServiceDescriptor>>
            CreateCollectionDescriptorMap(
                IReadOnlyList<ServiceDescriptor> descriptors)
        {
            Dictionary<Type, List<ServiceDescriptor>> groups =
                new Dictionary<Type, List<ServiceDescriptor>>();

            foreach (ServiceDescriptor descriptor in descriptors)
            {
                if (!descriptor.IsCollection)
                {
                    continue;
                }

                if (!groups.TryGetValue(
                        descriptor.ServiceType,
                        out List<ServiceDescriptor> group))
                {
                    group = new List<ServiceDescriptor>();
                    groups.Add(
                        descriptor.ServiceType,
                        group);
                }

                group.Add(descriptor);
            }

            Dictionary<
                Type,
                IReadOnlyList<ServiceDescriptor>> result =
                new Dictionary<
                    Type,
                    IReadOnlyList<ServiceDescriptor>>(
                        groups.Count);

            foreach (KeyValuePair<Type, List<ServiceDescriptor>> pair
                     in groups)
            {
                result.Add(
                    pair.Key,
                    pair.Value);
            }

            return result;
        }

        private static Dictionary<ServiceDescriptor, object>
            CreateSingletonMap(
            IReadOnlyList<ServiceDescriptor> descriptors)
        {
            var result =
                new Dictionary<ServiceDescriptor, object>();

            foreach (var descriptor in descriptors)
            {
                if (descriptor.Instance == null)
                {
                    continue;
                }

                result.Add(
                    descriptor,
                    descriptor.Instance);
            }

            return result;
        }

        private static bool TryGetCollectionElementType(
            Type serviceType,
            out Type elementType)
        {
            elementType = null;

            if (!serviceType.IsGenericType)
            {
                return false;
            }

            Type definition =
                serviceType.GetGenericTypeDefinition();

            if (definition != typeof(IEnumerable<>) &&
                definition != typeof(IReadOnlyCollection<>) &&
                definition != typeof(IReadOnlyList<>))
            {
                return false;
            }

            elementType =
                serviceType.GetGenericArguments()[0];

            return true;
        }

        private void RollbackFailedResolution(
            int ownershipStartIndex,
            int singletonStartIndex,
            Exception resolutionFailure)
        {
            // Only singletons created after this root call began are removed.
            // Pre-registered instances are never in this log.
            for (int index = _createdSingletons.Count - 1;
                 index >= singletonStartIndex;
                 index--)
            {
                _singletons.Remove(_createdSingletons[index]);
                _createdSingletons.RemoveAt(index);
            }

            List<Exception> cleanupFailures = null;

            for (int index = _ownedDisposables.Count - 1;
                 index >= ownershipStartIndex;
                 index--)
            {
                IDisposable disposable = _ownedDisposables[index];
                _ownedDisposables.RemoveAt(index);

                try
                {
                    disposable.Dispose();
                }
                catch (Exception exception)
                {
                    if (cleanupFailures == null)
                    {
                        cleanupFailures = new List<Exception>();
                    }

                    cleanupFailures.Add(exception);
                }
            }

            if (cleanupFailures == null)
            {
                return;
            }

            cleanupFailures.Insert(0, resolutionFailure);

            throw new AggregateException(
                "Service resolution failed and rollback cleanup also failed.",
                cleanupFailures);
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
            IDisposable[] ownedDisposables;

            lock (_syncRoot)
            {
                if (_disposed)
                {
                    return;
                }

                _disposed = true;
                ownedDisposables = _ownedDisposables.ToArray();
                _ownedDisposables.Clear();
                _singletons.Clear();
                _createdSingletons.Clear();
                _descriptors.Clear();
                _collectionDescriptors.Clear();
            }

            List<Exception> exceptions = null;

            for (int index = ownedDisposables.Length - 1;
                 index >= 0;
                 index--)
            {
                try
                {
                    ownedDisposables[index].Dispose();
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
            private ResolutionContext _context;

            public ContextualServiceProvider(
                ServiceResolver provider,
                ResolutionContext context)
            {
                _provider = provider
                    ?? throw new ArgumentNullException(nameof(provider));

                _context = context
                    ?? throw new ArgumentNullException(nameof(context));
            }

            public void ReleaseResolutionContext()
            {
                System.Threading.Interlocked.Exchange(
                    ref _context,
                    null);
            }

            public object GetService(
                Type serviceType)
            {
                if (serviceType == null)
                {
                    throw new ArgumentNullException(nameof(serviceType));
                }

                ResolutionContext context =
                    System.Threading.Volatile.Read(ref _context);

                return context == null
                    ? _provider.GetService(serviceType)
                    : _provider.ResolveWithContext(
                        serviceType,
                        context);
            }
        }
    }
}
