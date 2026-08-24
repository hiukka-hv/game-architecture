using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Core.Modules;

namespace UnityArchitect.Platforms.Unity.Scene
{
    [DisallowMultipleComponent]
    public abstract class UnitySceneServiceScope :
        MonoBehaviour
    {
        private IServiceResolver _resolver;
        private ISceneServiceLifetime[] _lifetimes =
            Array.Empty<ISceneServiceLifetime>();

        private IDisposable _sharedRegistration;
        private int _initializedLifetimeCount;
        private bool _disposed;

        internal abstract bool IsShared { get; }

        internal async UniTask<IServiceProvider> InitializeAsync(
            IServiceProvider parentProvider,
            UnitySceneServiceRegistry registry,
            CancellationToken cancellationToken = default)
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
                ModuleCollection modules = new ModuleCollection();

                for (int index = 0; index < installers.Length; index++)
                {
                    modules.Add(installers[index]);
                }

                modules.Build(services);
                bool hasLocalLifetimes =
                    services.ContainsCollection<ISceneServiceLifetime>();

                _resolver = services.Build(parentProvider);
                _lifetimes = hasLocalLifetimes
                    ? CopyLifetimes(
                        _resolver.GetServices<ISceneServiceLifetime>())
                    : Array.Empty<ISceneServiceLifetime>();

                for (int index = 0;
                     index < _lifetimes.Length;
                     index++)
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    _initializedLifetimeCount++;

                    await _lifetimes[index]
                        .InitializeAsync(cancellationToken);
                }

                cancellationToken.ThrowIfCancellationRequested();

                if (IsShared)
                {
                    _sharedRegistration =
                        registry.Publish(_resolver);
                }

                return _resolver;
            }
            catch (Exception initializationException)
            {
                try
                {
                    await ReleaseAsync(
                        CancellationToken.None);
                }
                catch (Exception cleanupException)
                {
                    throw new AggregateException(
                        $"Scene service scope '{name}' failed during " +
                        "initialization and cleanup.",
                        initializationException,
                        cleanupException);
                }

                throw;
            }
        }

        internal async UniTask ShutdownAsync(
            CancellationToken cancellationToken = default)
        {
            if (_disposed)
            {
                return;
            }

            cancellationToken.ThrowIfCancellationRequested();

            try
            {
                await ReleaseAsync(
                    CancellationToken.None);
            }
            finally
            {
                _disposed = true;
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

        private async UniTask ReleaseAsync(
            CancellationToken cancellationToken)
        {
            List<Exception> exceptions = null;

            try
            {
                _sharedRegistration?.Dispose();
            }
            catch (Exception exception)
            {
                AddException(
                    ref exceptions,
                    exception);
            }
            finally
            {
                _sharedRegistration = null;
            }

            for (int index = _initializedLifetimeCount - 1;
                 index >= 0;
                 index--)
            {
                try
                {
                    await _lifetimes[index]
                        .ShutdownAsync(cancellationToken);
                }
                catch (Exception exception)
                {
                    AddException(
                        ref exceptions,
                        exception);
                }
            }

            _initializedLifetimeCount = 0;
            _lifetimes = Array.Empty<ISceneServiceLifetime>();

            try
            {
                _resolver?.Dispose();
            }
            catch (Exception exception)
            {
                AddException(
                    ref exceptions,
                    exception);
            }
            finally
            {
                _resolver = null;
            }

            if (exceptions != null)
            {
                throw new AggregateException(
                    $"Scene service scope '{name}' failed during shutdown.",
                    exceptions);
            }
        }

        private static ISceneServiceLifetime[] CopyLifetimes(
            IReadOnlyList<ISceneServiceLifetime> lifetimes)
        {
            ISceneServiceLifetime[] result =
                new ISceneServiceLifetime[lifetimes.Count];

            for (int index = 0;
                 index < lifetimes.Count;
                 index++)
            {
                result[index] = lifetimes[index]
                    ?? throw new InvalidOperationException(
                        $"Scene service lifetime at index {index} is null.");
            }

            return result;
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
