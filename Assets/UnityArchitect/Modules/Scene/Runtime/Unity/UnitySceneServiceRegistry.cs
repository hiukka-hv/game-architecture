using System;
using System.Collections.Generic;
using UnityArchitect.Core.DependencyInjection;

namespace UnityArchitect.Platforms.Unity.Scene
{
    internal sealed class UnitySceneServiceRegistry :
        ISharedServiceProvider
    {
        private readonly List<IServiceProvider> _providers =
            new List<IServiceProvider>();

        private readonly object _syncRoot = new object();

        public IServiceProvider CreateParentProvider(
            IServiceProvider applicationProvider)
        {
            if (applicationProvider == null)
            {
                throw new ArgumentNullException(
                    nameof(applicationProvider));
            }

            lock (_syncRoot)
            {
                IServiceProvider[] providers =
                    new IServiceProvider[_providers.Count + 1];

                for (int index = 0;
                     index < _providers.Count;
                     index++)
                {
                    providers[index] =
                        _providers[_providers.Count - index - 1];
                }

                providers[providers.Length - 1] =
                    applicationProvider;

                return new CompositeServiceProvider(providers);
            }
        }

        public IDisposable Publish(
            IServiceProvider provider)
        {
            if (provider == null)
            {
                throw new ArgumentNullException(nameof(provider));
            }

            lock (_syncRoot)
            {
                if (_providers.Contains(provider))
                {
                    throw new InvalidOperationException(
                        "Scene service provider has already been published.");
                }

                _providers.Add(provider);
            }

            return new Registration(this, provider);
        }

        public object GetService(
            Type serviceType)
        {
            if (serviceType == null)
            {
                throw new ArgumentNullException(nameof(serviceType));
            }

            IServiceProvider[] providers;

            lock (_syncRoot)
            {
                providers = _providers.ToArray();
            }

            for (int index = providers.Length - 1;
                 index >= 0;
                 index--)
            {
                object service =
                    providers[index].GetService(serviceType);

                if (service != null)
                {
                    return service;
                }
            }

            return null;
        }

        private void Remove(
            IServiceProvider provider)
        {
            lock (_syncRoot)
            {
                _providers.Remove(provider);
            }
        }

        private sealed class CompositeServiceProvider :
            IServiceProvider
        {
            private readonly IServiceProvider[] _providers;

            public CompositeServiceProvider(
                IServiceProvider[] providers)
            {
                _providers = providers
                    ?? throw new ArgumentNullException(
                        nameof(providers));
            }

            public object GetService(
                Type serviceType)
            {
                if (serviceType == null)
                {
                    throw new ArgumentNullException(nameof(serviceType));
                }

                for (int index = 0;
                     index < _providers.Length;
                     index++)
                {
                    object service =
                        _providers[index].GetService(serviceType);

                    if (service != null)
                    {
                        return service;
                    }
                }

                return null;
            }
        }

        private sealed class Registration : IDisposable
        {
            private UnitySceneServiceRegistry _registry;
            private IServiceProvider _provider;

            public Registration(
                UnitySceneServiceRegistry registry,
                IServiceProvider provider)
            {
                _registry = registry;
                _provider = provider;
            }

            public void Dispose()
            {
                UnitySceneServiceRegistry registry = _registry;
                IServiceProvider provider = _provider;

                if (registry == null || provider == null)
                {
                    return;
                }

                _registry = null;
                _provider = null;

                registry.Remove(provider);
            }
        }
    }
}
