using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityArchitect.Platforms.Unity.MVP;

namespace UnityArchitect.Platforms.Unity.Scene
{
    [DisallowMultipleComponent]
    public sealed class UnitySceneRoot :
        MonoBehaviour,
        ISceneRoot
    {
        [SerializeField]
        private ViewRoot[] viewRoots;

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

            ValidateConfiguration();

            int initializedCount = 0;

            try
            {
                for (int index = 0;
                     index < viewRoots.Length;
                     index++)
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    viewRoots[index].Initialize(
                        serviceProvider);

                    initializedCount++;
                }

                await UniTask.Yield(
                    PlayerLoopTiming.LastPostLateUpdate,
                    cancellationToken);

                Canvas.ForceUpdateCanvases();

                _initialized = true;
            }
            catch
            {
                DisposeRange(
                    initializedCount);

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
                    if (exceptions == null)
                    {
                        exceptions =
                            new List<Exception>();
                    }

                    exceptions.Add(
                        exception);
                }
            }

            _initialized = false;
            _disposed = true;

            if (exceptions != null)
            {
                throw new AggregateException(
                    $"One or more ViewRoots in scene root '{name}' " +
                    "failed during shutdown.",
                    exceptions);
            }

            return UniTask.CompletedTask;
        }

        private void DisposeRange(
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

        private void ValidateConfiguration()
        {
            if (viewRoots == null)
            {
                throw new InvalidOperationException(
                    $"Scene root '{name}' ViewRoot collection is null.");
            }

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

        private void ThrowIfDisposed()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(
                    name);
            }
        }
    }
}