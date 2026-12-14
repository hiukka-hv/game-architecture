using System;
using System.Collections.Generic;
using UnityEngine;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Core.Lifecycle;
using UnityArchitect.Systems.Advertising;

namespace UnityArchitect.Platforms.Unity.Advertising
{
    [AddComponentMenu("Unity Architect/Advertising/Advertising Scope")]
    [DisallowMultipleComponent]
    public sealed class UnityAdvertisingScope :
        MonoBehaviour,
        IScopeLifecycleParticipant
    {
        private UnityAdvertisingComponent[] _components =
            Array.Empty<UnityAdvertisingComponent>();
        private bool _initialized;
        private bool _entered;
        private bool _disposing;
        private bool _disposed;

        public int ComponentCount => _components.Length;
        public bool IsInitialized => _initialized;

        public void Initialize(IServiceProvider serviceProvider)
        {
            if (_disposed || _disposing)
            {
                throw new ObjectDisposedException(name);
            }

            if (_initialized)
            {
                return;
            }

            if (serviceProvider == null)
            {
                throw new ArgumentNullException(nameof(serviceProvider));
            }

            IAdvertisingService service =
                serviceProvider.GetRequiredService<IAdvertisingService>();
            _components = DiscoverComponents();
            int attemptedCount = 0;

            try
            {
                for (int index = 0; index < _components.Length; index++)
                {
                    attemptedCount++;
                    _components[index].Initialize(service);
                }

                _initialized = true;
            }
            catch (Exception initializationException)
            {
                List<Exception> exceptions = RollBackInitialization(initializationException, attemptedCount);

                if (exceptions.Count == 1)
                {
                    throw;
                }

                throw new AggregateException(
                    $"Advertising scope '{name}' failed during initialization and cleanup.",
                    exceptions);
            }
        }

        // Rollback disposes components permanently; this scope cannot be retried.
        private List<Exception> RollBackInitialization(Exception initializationException, int attemptedCount)
        {
            _disposed = true;
            var exceptions = new List<Exception> { initializationException };

            for (int index = attemptedCount - 1; index >= 0; index--)
            {
                try
                {
                    _components[index].DisposeRuntime();
                }
                catch (Exception cleanupException)
                {
                    exceptions.Add(cleanupException);
                }
            }

            _components = Array.Empty<UnityAdvertisingComponent>();
            _initialized = false;
            _entered = false;
            return exceptions;
        }

        public void Enter()
        {
            if (_disposed || _disposing)
            {
                throw new ObjectDisposedException(name);
            }

            if (!_initialized)
            {
                throw new InvalidOperationException(
                    $"Advertising scope '{name}' must be initialized before entering.");
            }

            if (_entered)
            {
                return;
            }

            int enteredCount = 0;

            try
            {
                for (int index = 0; index < _components.Length; index++)
                {
                    enteredCount++;
                    _components[index].Enter();
                }

                _entered = true;
            }
            catch (Exception enterException)
            {
                List<Exception> exceptions =
                    new List<Exception> { enterException };

                for (int index = enteredCount - 1; index >= 0; index--)
                {
                    try
                    {
                        _components[index].Exit();
                    }
                    catch (Exception rollbackException)
                    {
                        exceptions.Add(rollbackException);
                    }
                }

                _entered = false;

                if (exceptions.Count == 1)
                {
                    throw;
                }

                throw new AggregateException(
                    $"Advertising scope '{name}' failed while entering " +
                    "and rolling back components.",
                    exceptions);
            }
        }

        public void Exit()
        {
            if (_disposed || !_entered)
            {
                return;
            }

            List<Exception> exceptions = null;

            for (int index = _components.Length - 1; index >= 0; index--)
            {
                try
                {
                    _components[index].Exit();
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

            _entered = false;

            if (exceptions != null)
            {
                throw new AggregateException(
                    $"Advertising scope '{name}' failed while exiting.",
                    exceptions);
            }
        }

        public void Dispose()
        {
            if (_disposed || _disposing)
            {
                return;
            }

            _disposing = true;
            List<Exception> exceptions = new List<Exception>();

            try
            {
                Exit();
            }
            catch (Exception exception)
            {
                exceptions.Add(exception);
            }

            for (int index = _components.Length - 1; index >= 0; index--)
            {
                try
                {
                    _components[index]?.DisposeRuntime();
                }
                catch (Exception exception)
                {
                    exceptions.Add(exception);
                }
            }

            _components = Array.Empty<UnityAdvertisingComponent>();
            _initialized = false;
            _entered = false;
            _disposed = true;
            _disposing = false;

            if (exceptions.Count > 0)
            {
                throw new AggregateException(
                    $"Advertising scope '{name}' failed while disposing.",
                    exceptions);
            }
        }

        private void OnDestroy()
        {
            Dispose();
        }

        private UnityAdvertisingComponent[] DiscoverComponents()
        {
            UnityAdvertisingComponent[] discovered =
                GetComponentsInChildren<UnityAdvertisingComponent>(true);
            var owned = new List<UnityAdvertisingComponent>(discovered.Length);

            for (int index = 0; index < discovered.Length; index++)
            {
                UnityAdvertisingComponent component = discovered[index];

                if (component != null &&
                    ReferenceEquals(
                        component.GetComponentInParent<
                            UnityAdvertisingScope>(true),
                        this))
                {
                    owned.Add(component);
                }
            }

            return owned.ToArray();
        }
    }
}
