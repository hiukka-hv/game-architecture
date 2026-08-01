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
        private bool _entered;
        private bool _disposed;

        public bool IsInitialized =>
            _initialized;

        public bool IsEntered =>
            _entered;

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
                    await CreateSceneProviderAsync(
                        serviceProvider,
                        _serviceScope,
                        cancellationToken);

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
            catch (Exception initializationException)
            {
                List<Exception> cleanupExceptions = null;

                DisposeViewRange(
                    initializedViewCount,
                    ref cleanupExceptions);

                try
                {
                    await ReleaseServiceScopeAsync(
                        CancellationToken.None);
                }
                catch (Exception exception)
                {
                    AddException(
                        ref cleanupExceptions,
                        exception);
                }

                if (cleanupExceptions != null)
                {
                    throw new AggregateException(
                        $"Scene root '{name}' failed during initialization " +
                        "and cleanup.",
                        PrependException(
                            initializationException,
                            cleanupExceptions));
                }

                throw;
            }
        }

        public UniTask EnterAsync(
            CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();
            cancellationToken.ThrowIfCancellationRequested();

            if (!_initialized)
            {
                throw new InvalidOperationException(
                    $"Scene root '{name}' must be initialized before entering.");
            }

            if (_entered)
            {
                return UniTask.CompletedTask;
            }

            int enteredViewCount = 0;

            try
            {
                for (int index = 0;
                     index < viewRoots.Length;
                     index++)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    viewRoots[index].Enter();
                    enteredViewCount++;
                }

                _entered = true;
                return UniTask.CompletedTask;
            }
            catch (Exception enterException)
            {
                List<Exception> rollbackExceptions = null;

                for (int index = enteredViewCount - 1;
                     index >= 0;
                     index--)
                {
                    try
                    {
                        viewRoots[index].Exit();
                    }
                    catch (Exception exception)
                    {
                        AddException(
                            ref rollbackExceptions,
                            exception);
                    }
                }

                if (rollbackExceptions != null)
                {
                    throw new AggregateException(
                        $"Scene root '{name}' failed while entering and " +
                        "rolling back views.",
                        PrependException(
                            enterException,
                            rollbackExceptions));
                }

                throw;
            }
        }

        public UniTask ExitAsync(
            CancellationToken cancellationToken = default)
        {
            if (_disposed || !_entered)
            {
                return UniTask.CompletedTask;
            }

            cancellationToken.ThrowIfCancellationRequested();

            List<Exception> exceptions = null;

            for (int index = viewRoots.Length - 1;
                 index >= 0;
                 index--)
            {
                try
                {
                    viewRoots[index].Exit();
                }
                catch (Exception exception)
                {
                    AddException(
                        ref exceptions,
                        exception);
                }
            }

            _entered = false;

            if (exceptions != null)
            {
                throw new AggregateException(
                    $"One or more views in scene root '{name}' failed while exiting.",
                    exceptions);
            }

            return UniTask.CompletedTask;
        }

        public async UniTask ShutdownAsync(
            CancellationToken cancellationToken = default)
        {
            if (_disposed)
            {
                return;
            }

            cancellationToken.ThrowIfCancellationRequested();

            List<Exception> exceptions = null;

            try
            {
                await ExitAsync(CancellationToken.None);
            }
            catch (Exception exception)
            {
                AddException(
                    ref exceptions,
                    exception);
            }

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
                await ReleaseServiceScopeAsync(
                    CancellationToken.None);
            }
            catch (Exception exception)
            {
                AddException(
                    ref exceptions,
                    exception);
            }

            _initialized = false;
            _entered = false;
            _disposed = true;

            if (exceptions != null)
            {
                throw new AggregateException(
                    $"One or more objects in scene root '{name}' " +
                    "failed during shutdown.",
                    exceptions);
            }

        }

        private static async UniTask<IServiceProvider>
            CreateSceneProviderAsync(
            IServiceProvider applicationProvider,
            UnitySceneServiceScope serviceScope,
            CancellationToken cancellationToken)
        {
            UnitySceneServiceRegistry registry =
                applicationProvider.GetRequiredService<
                    UnitySceneServiceRegistry>();

            IServiceProvider parentProvider =
                registry.CreateParentProvider(
                    applicationProvider);

            if (serviceScope == null)
            {
                return parentProvider;
            }

            return await serviceScope.InitializeAsync(
                parentProvider,
                registry,
                cancellationToken);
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
            int count,
            ref List<Exception> exceptions)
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
                catch (Exception exception)
                {
                    AddException(
                        ref exceptions,
                        exception);
                }
            }

            _initialized = false;
        }

        private async UniTask ReleaseServiceScopeAsync(
            CancellationToken cancellationToken)
        {
            UnitySceneServiceScope scope =
                _serviceScope;

            _serviceScope = null;

            if (scope != null)
            {
                await scope.ShutdownAsync(
                    cancellationToken);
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

            HashSet<ViewRoot> uniqueViewRoots =
                new HashSet<ViewRoot>();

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

                if (!uniqueViewRoots.Add(viewRoot))
                {
                    throw new InvalidOperationException(
                        $"Scene root '{name}' contains ViewRoot " +
                        $"'{viewRoot.name}' more than once.");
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

        private static List<Exception> PrependException(
            Exception primaryException,
            List<Exception> secondaryExceptions)
        {
            List<Exception> result =
                new List<Exception>(
                    secondaryExceptions.Count + 1)
                {
                    primaryException
                };

            result.AddRange(secondaryExceptions);
            return result;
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
