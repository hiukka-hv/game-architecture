using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityArchitect.Core.Application;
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
        private readonly List<Exception> _terminalShutdownFailures =
            new List<Exception>();
        private volatile bool _hasPendingCleanup;
        private bool _shutdownStarted;
        private bool _disposed;

        internal abstract bool IsShared { get; }

        internal bool HasPendingCleanup => _hasPendingCleanup;

        internal async UniTask<IServiceProvider> InitializeAsync(
            IServiceProvider parentProvider,
            UnitySceneServiceRegistry registry,
            CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();

            if (_shutdownStarted)
            {
                throw new InvalidOperationException(
                    $"Scene service scope '{name}' cannot initialize after cleanup began.");
            }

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
                _hasPendingCleanup = true;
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
                        CancellationToken.None,
                        false);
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

            await ReleaseAsync(CancellationToken.None, true);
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
            CancellationToken cancellationToken,
            bool retainTerminalFailures)
        {
            _shutdownStarted = true;
            List<Exception> exceptions = null;
            bool hasPendingLifetime = false;

            try
            {
                _sharedRegistration?.Dispose();
            }
            catch (Exception exception)
            {
                AddException(
                    ref exceptions,
                    exception);
                if (retainTerminalFailures)
                {
                    _terminalShutdownFailures.Add(exception);
                }
            }
            finally
            {
                _sharedRegistration = null;
            }

            for (int index = _initializedLifetimeCount - 1;
                 index >= 0;
                 index--)
            {
                ISceneServiceLifetime lifetime = _lifetimes[index];
                if (lifetime == null)
                {
                    continue;
                }

                Exception failure = null;
                try
                {
                    await lifetime.ShutdownAsync(cancellationToken);
                }
                catch (Exception exception)
                {
                    failure = exception;
                }

                bool pending = lifetime is IShutdownCleanupState cleanup &&
                               cleanup.HasPendingCleanup;

                if (pending)
                {
                    hasPendingLifetime = true;
                    AddException(
                        ref exceptions,
                        failure ?? new InvalidOperationException(
                            $"Scene service lifetime '{lifetime.GetType().FullName}' " +
                            "still owns cleanup."));
                    // Earlier lifetimes may still be needed by this owner.
                    break;
                }
                else
                {
                    _lifetimes[index] = null;
                    if (failure != null)
                    {
                        AddException(ref exceptions, failure);
                        if (retainTerminalFailures)
                        {
                            _terminalShutdownFailures.Add(failure);
                        }
                    }
                }
            }

            if (!hasPendingLifetime)
            {
                _initializedLifetimeCount = 0;
                _lifetimes = Array.Empty<ISceneServiceLifetime>();
                IServiceResolver resolver = _resolver;
                _resolver = null;

                try
                {
                    resolver?.Dispose();
                }
                catch (Exception exception)
                {
                    AddException(ref exceptions, exception);
                    if (retainTerminalFailures)
                    {
                        _terminalShutdownFailures.Add(exception);
                    }
                }

                _disposed = true;
            }

            _hasPendingCleanup = hasPendingLifetime;

            if (retainTerminalFailures &&
                _terminalShutdownFailures.Count > 0)
            {
                List<Exception> combined =
                    new List<Exception>(_terminalShutdownFailures);
                if (exceptions != null)
                {
                    for (int index = 0; index < exceptions.Count; index++)
                    {
                        if (!_terminalShutdownFailures.Contains(exceptions[index]))
                        {
                            combined.Add(exceptions[index]);
                        }
                    }
                }

                exceptions = combined;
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
