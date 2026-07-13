using System;
using System.Collections.Generic;
using UnityEngine;
using UnityArchitect.Core.DependencyInjection;

namespace UnityArchitect.Platforms.Unity.Scene
{
    [DisallowMultipleComponent]
    public abstract class UnitySceneServiceScope :
        MonoBehaviour
    {
        private IServiceResolver _resolver;
        private IDisposable _sharedRegistration;
        private bool _disposed;

        internal abstract bool IsShared { get; }

        internal IServiceProvider Initialize(
            IServiceProvider parentProvider,
            UnitySceneServiceRegistry registry)
        {
            ThrowIfDisposed();

            if (_resolver != null)
            {
                return _resolver;
            }

            if (parentProvider == null)
            {
                throw new ArgumentNullException(
                    nameof(parentProvider));
            }

            if (registry == null)
            {
                throw new ArgumentNullException(nameof(registry));
            }

            UnitySceneServiceInstaller[] installers =
                DiscoverInstallers();

            ValidateConfiguration(installers);

            ServiceCollection services =
                new ServiceCollection();

            try
            {
                for (int index = 0;
                     index < installers.Length;
                     index++)
                {
                    installers[index].Install(services);
                }

                _resolver = services.Build(parentProvider);

                if (IsShared)
                {
                    _sharedRegistration =
                        registry.Publish(_resolver);
                }

                return _resolver;
            }
            catch
            {
                Release(true);
                throw;
            }
        }

        internal void Shutdown()
        {
            if (_disposed)
            {
                return;
            }

            List<Exception> exceptions = null;

            try
            {
                _sharedRegistration?.Dispose();
            }
            catch (Exception exception)
            {
                AddException(ref exceptions, exception);
            }
            finally
            {
                _sharedRegistration = null;
            }

            try
            {
                _resolver?.Dispose();
            }
            catch (Exception exception)
            {
                AddException(ref exceptions, exception);
            }
            finally
            {
                _resolver = null;
            }

            _disposed = true;

            if (exceptions != null)
            {
                throw new AggregateException(
                    $"Scene service scope '{name}' failed during shutdown.",
                    exceptions);
            }
        }

        private UnitySceneServiceInstaller[] DiscoverInstallers()
        {
            return transform.GetComponentsInChildren<
                UnitySceneServiceInstaller>(
                    true);
        }

        private void ValidateConfiguration(
            UnitySceneServiceInstaller[] installers)
        {
            if (!isActiveAndEnabled)
            {
                throw new InvalidOperationException(
                    $"Scene service scope '{name}' must be active and enabled.");
            }

            for (int index = 0;
                 index < installers.Length;
                 index++)
            {
                UnitySceneServiceInstaller installer =
                    installers[index];

                if (!installer.isActiveAndEnabled)
                {
                    throw new InvalidOperationException(
                        $"Scene service installer '{installer.GetType().FullName}' " +
                        $"under scope '{name}' is not active and enabled.");
                }
            }
        }

        private void Release(
            bool preserveOriginalException)
        {
            try
            {
                _sharedRegistration?.Dispose();
            }
            catch when (preserveOriginalException)
            {
            }
            finally
            {
                _sharedRegistration = null;
            }

            try
            {
                _resolver?.Dispose();
            }
            catch when (preserveOriginalException)
            {
            }
            finally
            {
                _resolver = null;
            }
        }

        private static void AddException(
            ref List<Exception> exceptions,
            Exception exception)
        {
            if (exceptions == null)
            {
                exceptions = new List<Exception>();
            }

            exceptions.Add(exception);
        }

        private void ThrowIfDisposed()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(name);
            }
        }
    }
}
