using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.MVP;

namespace UnityArchitect.Platforms.Unity.Scene
{
    [DisallowMultipleComponent]
    public sealed class UnitySceneRoot :
        MonoBehaviour,
        ISceneRoot
    {
        [SerializeField]
        private ViewRoot[] viewRoots =
            Array.Empty<ViewRoot>();

        private UnitySceneServiceScope _serviceScope;
        private bool _initialized;
        private bool _disposed;

        public bool IsInitialized =>
            _initialized;

        public async UniTask InitializeAsync(
            IServiceProvider serviceProvider,
            CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();

            if (_initialized)
            {
                return;
            }

            if (serviceProvider == null)
            {
                throw new ArgumentNullException(
                    nameof(serviceProvider));
            }

            _serviceScope = DiscoverServiceScope();

            ValidateConfiguration(_serviceScope);

            int initializedViewCount = 0;

            try
            {
                IServiceProvider sceneProvider =
                    CreateSceneProvider(
                        serviceProvider,
                        _serviceScope);

                for (int index = 0;
                     index < viewRoots.Length;
                     index++)
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    viewRoots[index].Initialize(
                        sceneProvider);

                    initializedViewCount++;
                }

                await UniTask.Yield(
                    PlayerLoopTiming.LastPostLateUpdate,
                    cancellationToken);

                Canvas.ForceUpdateCanvases();

                _initialized = true;
            }
            catch
            {
                DisposeViewRange(initializedViewCount);
                ReleaseServiceScope(true);

                throw;
            }
        }

        public UniTask ShutdownAsync(
            CancellationToken cancellationToken = default)
        {
            if (_disposed)
            {
                return UniTask.CompletedTask;
            }

            cancellationToken.ThrowIfCancellationRequested();

            List<Exception> exceptions = null;

            for (int index = viewRoots.Length - 1;
                 index >= 0;
                 index--)
            {
                ViewRoot viewRoot =
                    viewRoots[index];

                if (viewRoot == null ||
                    viewRoot.IsDisposed)
                {
                    continue;
                }

                try
                {
                    viewRoot.Dispose();
                }
                catch (Exception exception)
                {
                    AddException(
                        ref exceptions,
                        exception);
                }
            }

            try
            {
                ReleaseServiceScope(false);
            }
            catch (Exception exception)
            {
                AddException(
                    ref exceptions,
                    exception);
            }

            _initialized = false;
            _disposed = true;

            if (exceptions != null)
            {
                throw new AggregateException(
                    $"One or more objects in scene root '{name}' " +
                    "failed during shutdown.",
                    exceptions);
            }

            return UniTask.CompletedTask;
        }

        private static IServiceProvider CreateSceneProvider(
            IServiceProvider applicationProvider,
            UnitySceneServiceScope serviceScope)
        {
            UnitySceneServiceRegistry registry =
                applicationProvider.GetRequiredService<
                    UnitySceneServiceRegistry>();

            IServiceProvider parentProvider =
                registry.CreateParentProvider(
                    applicationProvider);

            return serviceScope != null
                ? serviceScope.Initialize(
                    parentProvider,
                    registry)
                : parentProvider;
        }

        private UnitySceneServiceScope DiscoverServiceScope()
        {
            UnitySceneServiceScope[] scopes =
                transform.GetComponentsInChildren<
                    UnitySceneServiceScope>(
                        true);

            if (scopes.Length > 1)
            {
                throw new InvalidOperationException(
                    $"Scene root '{name}' contains more than one " +
                    $"{nameof(UnitySceneServiceScope)}.");
            }

            return scopes.Length == 1
                ? scopes[0]
                : null;
        }

        private void DisposeViewRange(
            int count)
        {
            for (int index = count - 1;
                 index >= 0;
                 index--)
            {
                ViewRoot viewRoot =
                    viewRoots[index];

                if (viewRoot == null ||
                    viewRoot.IsDisposed)
                {
                    continue;
                }

                try
                {
                    viewRoot.Dispose();
                }
                catch
                {
                    // Preserve the original initialization exception.
                }
            }

            _initialized = false;
        }

        private void ReleaseServiceScope(
            bool preserveOriginalException)
        {
            UnitySceneServiceScope scope =
                _serviceScope;

            _serviceScope = null;

            try
            {
                scope?.Shutdown();
            }
            catch when (preserveOriginalException)
            {
            }
        }

        private void ValidateConfiguration(
            UnitySceneServiceScope serviceScope)
        {
            if (viewRoots == null)
            {
                throw new InvalidOperationException(
                    $"Scene root '{name}' ViewRoot collection is null.");
            }

            ValidateServiceInstallers(serviceScope);

            for (int index = 0;
                 index < viewRoots.Length;
                 index++)
            {
                ViewRoot viewRoot =
                    viewRoots[index];

                if (viewRoot == null)
                {
                    throw new InvalidOperationException(
                        $"Scene root '{name}' contains a null " +
                        $"ViewRoot at index {index}.");
                }

                if (!viewRoot.transform.IsChildOf(transform) &&
                    viewRoot.gameObject != gameObject)
                {
                    throw new InvalidOperationException(
                        $"ViewRoot '{viewRoot.name}' does not belong " +
                        $"to scene root '{name}'.");
                }
            }
        }

        private void ValidateServiceInstallers(
            UnitySceneServiceScope serviceScope)
        {
            UnitySceneServiceInstaller[] installers =
                transform.GetComponentsInChildren<
                    UnitySceneServiceInstaller>(
                        true);

            if (installers.Length == 0)
            {
                return;
            }

            if (serviceScope == null)
            {
                throw new InvalidOperationException(
                    $"Scene root '{name}' contains service installers but " +
                    "does not contain a scene service scope.");
            }

            for (int index = 0;
                 index < installers.Length;
                 index++)
            {
                Transform installerTransform =
                    installers[index].transform;

                if (installerTransform != serviceScope.transform &&
                    !installerTransform.IsChildOf(
                        serviceScope.transform))
                {
                    throw new InvalidOperationException(
                        $"Scene service installer '{installers[index].GetType().FullName}' " +
                        $"must be placed under service scope '{serviceScope.name}'.");
                }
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
