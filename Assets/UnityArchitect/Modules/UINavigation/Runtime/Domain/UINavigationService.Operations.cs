using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.UINavigation
{
    public sealed partial class UINavigationService
    {
        private static async Task TryCleanupAsync(
            Func<Task> cleanup,
            List<Exception> exceptions)
        {
            try
            {
                await cleanup();
            }
            catch (Exception exception)
            {
                exceptions.Add(exception);
            }
        }

        private static Exception Combine(
            string message,
            Exception primaryException,
            List<Exception> cleanupExceptions)
        {
            if (cleanupExceptions.Count == 0)
            {
                return primaryException;
            }

            Exception[] exceptions =
                new Exception[cleanupExceptions.Count + 1];
            exceptions[0] = primaryException;
            cleanupExceptions.CopyTo(exceptions, 1);

            return new AggregateException(message, exceptions);
        }

        private async Task ExecuteSerializedAsync(
            Func<CancellationToken, Task> operation,
            CancellationToken cancellationToken)
        {
            if (operation == null)
            {
                throw new ArgumentNullException(nameof(operation));
            }

            CancellationTokenSource operationSource =
                BeginOperation(cancellationToken);
            bool ownsGate = false;

            try
            {
                await _operationGate.WaitAsync(operationSource.Token);
                ownsGate = true;
                Interlocked.Exchange(ref _activeOperation, 1);
                NotifyChanged();
                operationSource.Token.ThrowIfCancellationRequested();

                await operation(operationSource.Token);
            }
            finally
            {
                if (ownsGate)
                {
                    Interlocked.Exchange(ref _activeOperation, 0);
                    _operationGate.Release();
                    NotifyChanged();
                }

                operationSource.Dispose();
                EndOperation();
            }
        }

        private async Task<TResult> ExecuteSerializedAsync<TResult>(
            Func<CancellationToken, Task<TResult>> operation,
            CancellationToken cancellationToken)
        {
            if (operation == null)
            {
                throw new ArgumentNullException(nameof(operation));
            }

            CancellationTokenSource operationSource =
                BeginOperation(cancellationToken);
            bool ownsGate = false;

            try
            {
                await _operationGate.WaitAsync(operationSource.Token);
                ownsGate = true;
                Interlocked.Exchange(ref _activeOperation, 1);
                NotifyChanged();
                operationSource.Token.ThrowIfCancellationRequested();

                return await operation(operationSource.Token);
            }
            finally
            {
                if (ownsGate)
                {
                    Interlocked.Exchange(ref _activeOperation, 0);
                    _operationGate.Release();
                    NotifyChanged();
                }

                operationSource.Dispose();
                EndOperation();
            }
        }

        private CancellationTokenSource BeginOperation(
            CancellationToken cancellationToken)
        {
            lock (_stateGate)
            {
                ThrowIfOperationDisposedLocked();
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

        private async Task<Entry> AcquireEntryAsync(
            string route,
            UINavigationLayer layer,
            UINavigationRequest request,
            int order,
            CancellationToken cancellationToken)
        {
            string requiredRoute = UINavigationRoute.Require(route);
            IUINavigationTargetLease lease =
                await _targetProvider.AcquireAsync(
                    requiredRoute,
                    layer,
                    cancellationToken);

            try
            {
                cancellationToken.ThrowIfCancellationRequested();
                return CreateEntry(
                    lease,
                    request,
                    layer,
                    order);
            }
            catch
            {
                lease?.Dispose();
                throw;
            }
        }

        private static Entry CreateEntry(
            IUINavigationTargetLease lease,
            UINavigationRequest request,
            UINavigationLayer layer,
            int order)
        {
            if (lease == null)
            {
                throw new InvalidOperationException(
                    $"UI Navigation target provider returned no {layer} " +
                    $"lease for route '{request.Route}'.");
            }

            IUINavigationTarget target = lease.Target;

            if (target == null)
            {
                throw new InvalidOperationException(
                    $"UI Navigation target lease returned no {layer} " +
                    $"target for route '{request.Route}'.");
            }

            if (target.Layer != layer ||
                !string.Equals(
                    target.Route,
                    request.Route,
                    StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    $"UI Navigation provider returned target " +
                    $"'{target.Route}' ({target.Layer}) for requested " +
                    $"route '{request.Route}' ({layer}).");
            }

            return new Entry(lease, request, order);
        }

        private string GetCurrentRoute(List<Entry> entries)
        {
            lock (_stateGate)
            {
                Entry current = GetLastLocked(entries);
                return current?.Request.Route;
            }
        }

        private int GetDepth(List<Entry> entries)
        {
            lock (_stateGate)
            {
                return entries.Count;
            }
        }

        private static Entry GetLastLocked(List<Entry> entries)
        {
            return entries.Count > 0
                ? entries[entries.Count - 1]
                : null;
        }

        private static void EnsureRouteNotPresentLocked(
            List<Entry> entries,
            string route,
            string stackName)
        {
            for (int index = 0; index < entries.Count; index++)
            {
                if (string.Equals(
                        entries[index].Request.Route,
                        route,
                        StringComparison.Ordinal))
                {
                    throw new InvalidOperationException(
                        $"UI Navigation {stackName} route '{route}' is " +
                        "already present in the stack.");
                }
            }
        }

        private static string[] CopyRoutes(List<Entry> entries)
        {
            string[] routes = new string[entries.Count];

            for (int index = 0; index < entries.Count; index++)
            {
                routes[index] = entries[index].Request.Route;
            }

            return routes;
        }

        private static void DisposeEntries(Entry[] entries)
        {
            for (int index = entries.Length - 1; index >= 0; index--)
            {
                ReleaseEntry(entries[index]);
            }
        }

        private static void ReleaseEntry(Entry entry)
        {
            if (entry == null)
            {
                return;
            }

            try
            {
                entry.Dispose();
            }
            catch (Exception exception)
            {
                Trace.TraceError(
                    "UI Navigation target lease release failed: {0}",
                    exception);
            }
        }

        private int CountActiveQueuedPopupsLocked()
        {
            int count = 0;

            foreach (QueuedPopup queuedPopup in _popupQueue)
            {
                if (!queuedPopup.IsCompleted)
                {
                    count++;
                }
            }

            return count;
        }

        private void CancelQueuedPopups()
        {
            QueuedPopup[] queuedPopups;

            lock (_stateGate)
            {
                queuedPopups = _popupQueue.ToArray();
                _popupQueue.Clear();
            }

            for (int index = 0; index < queuedPopups.Length; index++)
            {
                QueuedPopup queuedPopup = queuedPopups[index];
                queuedPopup.Cancel();
                queuedPopup.Dispose();
            }
        }

        private void NotifyChanged()
        {
            Action[] handlers;

            lock (_stateGate)
            {
                handlers = _changedHandlers;
            }

            for (int index = 0; index < handlers.Length; index++)
            {
                try
                {
                    handlers[index]();
                }
                catch (Exception exception)
                {
                    Trace.TraceError(
                        "UI Navigation Changed subscriber failed: {0}",
                        exception);
                }
            }
        }

        private static void ValidatePopupMode(
            UIPopupPresentationMode mode)
        {
            if (mode < UIPopupPresentationMode.Stack ||
                mode > UIPopupPresentationMode.Enqueue)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(mode),
                    mode,
                    "Unknown popup presentation mode.");
            }
        }

        private void ThrowIfOperationDisposedLocked()
        {
            ThrowIfDisposedLocked();

            if (!_initialized)
            {
                throw new InvalidOperationException(
                    "UI Navigation service must be initialized before " +
                    "performing navigation operations.");
            }
        }

        private void EnsureInitializedForOperation()
        {
            lock (_stateGate)
            {
                ThrowIfOperationDisposedLocked();
            }
        }

        private void ThrowIfDisposedLocked()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(
                    nameof(UINavigationService));
            }
        }

        public Task ShutdownAsync()
        {
            Dispose();
            return _shutdownCompletion.Task;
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
                _initialized = false;
                _initializing = false;
                _changedHandlers = Array.Empty<Action>();
            }

            try
            {
                _shutdownSource.Cancel();
                CancelQueuedPopups();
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

        private void DisposeOwnedResources()
        {
            Entry[] screens;
            Entry[] popups;

            lock (_stateGate)
            {
                screens = _screens.ToArray();
                popups = _popups.ToArray();
                _screens.Clear();
                _popups.Clear();
            }

            try
            {
                DisposeEntries(popups);
                DisposeEntries(screens);
                _shutdownSource.Dispose();
                _operationGate.Dispose();
                _shutdownCompletion.TrySetResult(true);
            }
            catch (Exception exception)
            {
                _shutdownCompletion.TrySetException(exception);
                throw;
            }
        }

    }
}
