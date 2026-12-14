using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using UnityEngine;
using UnityArchitect.Systems.Resource;

namespace UnityArchitect.Platforms.Unity.UINavigation
{
    internal sealed partial class UnityUINavigationTargetProvider
    {
        private CancellationTokenSource BeginOperation(
            CancellationToken cancellationToken)
        {
            lock (_stateGate)
            {
                ThrowIfDisposedLocked();
                _pendingOperationCount++;

                try
                {
                    return CancellationTokenSource.CreateLinkedTokenSource(
                        cancellationToken,
                        _shutdownSource.Token);
                }
                catch
                {
                    _pendingOperationCount--;
                    throw;
                }
            }
        }

        private void EndOperation()
        {
            bool disposeResources = false;

            lock (_stateGate)
            {
                _pendingOperationCount--;

                if (_disposed &&
                    _shutdownCancellationIssued &&
                    _pendingOperationCount == 0 &&
                    !_resourcesDisposed)
                {
                    _resourcesDisposed = true;
                    disposeResources = true;
                }
            }

            if (disposeResources)
            {
                DisposeOwnedResources();
            }
        }

        private void ReleaseOrDefer(IDisposable disposable)
        {
            if (disposable == null)
            {
                return;
            }

            try
            {
                disposable.Dispose();
            }
            catch (Exception exception)
            {
                Trace.TraceError(
                    "UI Navigation resource release failed: {0}",
                    exception);

                lock (_stateGate)
                {
                    if (!_resourcesDisposed)
                    {
                        _deferredReleases.Add(disposable);
                    }
                }
            }
        }

        private void DisposeOwnedResources()
        {
            List<IDisposable> resources = new List<IDisposable>();

            lock (_stateGate)
            {
                resources.AddRange(_residentLifecycleOrder);

                foreach (LoadedTarget target in _inactiveCache.Values)
                {
                    resources.Add(target);
                }

                foreach (IResourceHandle<GameObject> handle
                         in _preloadedAssets.Values)
                {
                    resources.Add(handle);
                }

                resources.AddRange(_deferredReleases);
                _inactiveCache.Clear();
                _preloadedAssets.Clear();
                _warmedTargets.Clear();
                _deferredReleases.Clear();
            }

            for (int index = resources.Count - 1; index >= 0; index--)
            {
                try
                {
                    resources[index].Dispose();
                }
                catch (Exception exception)
                {
                    Trace.TraceError(
                        "UI Navigation final resource release failed: {0}",
                        exception);
                }
            }

            _shutdownSource.Dispose();
            _operationGate.Dispose();
        }

        private static void DisposeResidentTargets(
            ResidentTarget[] residentTargets)
        {
            if (residentTargets == null)
            {
                return;
            }

            for (int index = residentTargets.Length - 1;
                 index >= 0;
                 index--)
            {
                try
                {
                    residentTargets[index]?.Dispose();
                }
                catch (Exception exception)
                {
                    Trace.TraceError(
                        "UI Navigation resident lifecycle release failed: " +
                        "{0}",
                        exception);
                }
            }
        }

        private void ThrowIfDisposedLocked()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(
                    nameof(UnityUINavigationTargetProvider));
            }
        }

        public void Dispose()
        {
            lock (_stateGate)
            {
                if (_disposed)
                {
                    return;
                }

                _disposed = true;
            }

            DetachLowMemory();

            try
            {
                _shutdownSource.Cancel();
            }
            finally
            {
                bool disposeResources = false;

                lock (_stateGate)
                {
                    _shutdownCancellationIssued = true;

                    if (_pendingOperationCount == 0 &&
                        !_resourcesDisposed)
                    {
                        _resourcesDisposed = true;
                        disposeResources = true;
                    }
                }

                if (disposeResources)
                {
                    DisposeOwnedResources();
                }
            }
        }
    }
}
