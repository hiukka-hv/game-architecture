using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityArchitect.Core.Application;

namespace UnityArchitect.Systems.Scene
{
    internal sealed class SceneService :
        ISceneService,
        IApplicationShutdownHandler,
        IShutdownCleanupState,
        IDisposable
    {
        private readonly SceneRegistry _registry;
        private readonly ISceneLoader _loader;

        private readonly Dictionary<string, ISceneOperation>
            _operations;
        private readonly List<string> _loadOrder;
        private readonly List<ISceneOperation> _rejectedOperations =
            new List<ISceneOperation>();

        private readonly SemaphoreSlim _gate;
        private readonly CancellationTokenSource _shutdownSource;
        private readonly object _stateLock;

        private volatile bool _disposed;
        private Task _shutdownTask;
        private string _activeSceneId;

        public SceneService(
            SceneRegistry registry,
            ISceneLoader loader)
        {
            _registry = registry
                ?? throw new ArgumentNullException(
                    nameof(registry));

            _loader = loader
                ?? throw new ArgumentNullException(
                    nameof(loader));

            _operations =
                new Dictionary<string, ISceneOperation>(
                    StringComparer.Ordinal);

            _loadOrder = new List<string>();

            _gate =
                new SemaphoreSlim(1, 1);

            _shutdownSource =
                new CancellationTokenSource();

            _stateLock = new object();
        }

        public bool HasPendingCleanup
        {
            get
            {
                lock (_stateLock)
                {
                    return _operations.Count > 0 || _rejectedOperations.Count > 0;
                }
            }
        }

        public bool IsLoaded(
            string sceneId)
        {
            ThrowIfDisposed();
            ValidateSceneId(sceneId);

            lock (_stateLock)
            {
                return _operations.ContainsKey(
                    sceneId);
            }
        }

        public bool IsContentActivated(
            string sceneId)
        {
            ThrowIfDisposed();
            ValidateSceneId(sceneId);

            lock (_stateLock)
            {
                return _operations.TryGetValue(
                           sceneId,
                           out ISceneOperation operation) &&
                       operation.IsContentActivated;
            }
        }

        public bool IsInitialized(
            string sceneId)
        {
            ThrowIfDisposed();
            ValidateSceneId(sceneId);

            lock (_stateLock)
            {
                return _operations.TryGetValue(
                           sceneId,
                           out ISceneOperation operation) &&
                       operation.IsInitialized;
            }
        }

        public bool IsEntered(
            string sceneId)
        {
            ThrowIfDisposed();
            ValidateSceneId(sceneId);

            lock (_stateLock)
            {
                return _operations.TryGetValue(
                           sceneId,
                           out ISceneOperation operation) &&
                       operation.IsEntered;
            }
        }

        public async Task LoadAsync(
            SceneRequest request,
            CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();

            if (request == null)
            {
                throw new ArgumentNullException(
                    nameof(request));
            }

            using (CancellationTokenSource operationSource =
                   CreateOperationSource(cancellationToken))
            {
                CancellationToken operationToken =
                    operationSource.Token;

                await _gate.WaitAsync(
                    operationToken);

                bool ownsOperationForCleanup = false;

                try
                {
                    ThrowIfDisposed();
                    // A semaphore grant can race its cancellation callback.
                    // Recheck before any cached-scene work or provider call.
                    operationToken.ThrowIfCancellationRequested();

                    if (TryGetOperation(
                            request.SceneId,
                            out ISceneOperation existingOperation))
                    {
                        if (request.ActivateOnLoad)
                        {
                            await PrepareOperationAsync(
                                existingOperation,
                                request.SetActiveScene,
                                operationToken);
                        }

                        return;
                    }

                    SceneDefinition definition =
                        _registry.Get(
                            request.SceneId);

                    ISceneOperation operation;

                    if (request.Progress != null &&
                        _loader is IProgressSceneLoader progressLoader)
                    {
                        operation = await progressLoader.LoadAsync(
                            definition,
                            request.Progress,
                            operationToken);
                    }
                    else
                    {
                        operation = await _loader.LoadAsync(
                            definition,
                            operationToken);
                    }

                    await ValidateLoadedOperationAsync(
                        request.SceneId,
                        operation);

                    lock (_stateLock)
                    {
                        _operations.Add(
                            request.SceneId,
                            operation);

                        _loadOrder.Add(request.SceneId);
                    }

                    ownsOperationForCleanup = true;

                    // A loader can finish after cancellation; retain ownership
                    // before throwing so the late result is cleaned up.
                    operationToken.ThrowIfCancellationRequested();

                    if (!request.ActivateOnLoad)
                    {
                        return;
                    }

                    await PrepareOperationAsync(
                        operation,
                        request.SetActiveScene,
                        operationToken);
                }
                catch (Exception loadException)
                {
                    if (ownsOperationForCleanup)
                    {
                        Exception cleanupException =
                            await TryCleanupFailedLoadAsync(
                                request.SceneId);

                        if (cleanupException != null)
                        {
                            throw new AggregateException(
                                $"Scene request '{request.SceneId}' failed " +
                                "and its owned operation could not be cleaned up.",
                                loadException,
                                cleanupException);
                        }
                    }

                    throw;
                }
                finally
                {
                    _gate.Release();
                }
            }
        }

        public async Task ActivateContentAsync(
            string sceneId,
            CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();
            ValidateSceneId(sceneId);

            using (CancellationTokenSource operationSource =
                   CreateOperationSource(cancellationToken))
            {
                CancellationToken operationToken =
                    operationSource.Token;

                await _gate.WaitAsync(
                    operationToken);

                try
                {
                    ThrowIfDisposed();

                    ISceneOperation operation =
                        GetRequiredOperation(
                            sceneId);

                    await operation.ActivateContentAsync(
                        operationToken);
                }
                finally
                {
                    _gate.Release();
                }
            }
        }

        public async Task SetAsActiveSceneAsync(
            string sceneId,
            CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();
            ValidateSceneId(sceneId);

            using (CancellationTokenSource operationSource =
                   CreateOperationSource(cancellationToken))
            {
                CancellationToken operationToken =
                    operationSource.Token;

                await _gate.WaitAsync(
                    operationToken);

                try
                {
                    ThrowIfDisposed();

                    ISceneOperation operation =
                        GetRequiredOperation(
                            sceneId);

                    ValidateReadyForActiveScene(
                        operation);

                    await SetActiveOperationAsync(
                        sceneId,
                        operation,
                        operationToken);
                }
                finally
                {
                    _gate.Release();
                }
            }
        }

        public async Task PrepareAsync(
            string sceneId,
            bool setAsActiveScene,
            CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();
            ValidateSceneId(sceneId);

            using (CancellationTokenSource operationSource =
                   CreateOperationSource(cancellationToken))
            {
                CancellationToken operationToken =
                    operationSource.Token;

                await _gate.WaitAsync(
                    operationToken);

                try
                {
                    ThrowIfDisposed();

                    ISceneOperation operation =
                        GetRequiredOperation(
                            sceneId);

                    await PrepareOperationAsync(
                        operation,
                        setAsActiveScene,
                        operationToken);
                }
                finally
                {
                    _gate.Release();
                }
            }
        }

        public async Task UnloadAsync(
            string sceneId,
            CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();
            ValidateSceneId(sceneId);

            using (CancellationTokenSource operationSource =
                   CreateOperationSource(cancellationToken))
            {
                CancellationToken operationToken =
                    operationSource.Token;

                await _gate.WaitAsync(
                    operationToken);

                try
                {
                    ThrowIfDisposed();

                    if (!TryGetOperation(
                            sceneId,
                            out ISceneOperation operation))
                    {
                        return;
                    }

                    SceneDefinition definition =
                        _registry.Get(sceneId);

                    if (definition.Persistent)
                    {
                        throw new InvalidOperationException(
                            $"Persistent scene '{sceneId}' cannot be unloaded during application flow.");
                    }

                    await operation.UnloadAsync(
                        operationToken);

                    lock (_stateLock)
                    {
                        _operations.Remove(
                            sceneId);

                        _loadOrder.Remove(sceneId);

                        if (string.Equals(
                                _activeSceneId,
                                sceneId,
                                StringComparison.Ordinal))
                        {
                            _activeSceneId = null;
                        }
                    }
                }
                finally
                {
                    _gate.Release();
                }
            }
        }

        private async Task PrepareOperationAsync(
            ISceneOperation operation,
            bool setAsActiveScene,
            CancellationToken cancellationToken)
        {
            await operation.ActivateContentAsync(
                cancellationToken);

            if (!operation.IsInitialized)
            {
                throw new InvalidOperationException(
                    $"Scene '{operation.SceneId}' was activated but its root was not initialized.");
            }

            if (setAsActiveScene)
            {
                await SetActiveOperationAsync(
                    operation.SceneId,
                    operation,
                    cancellationToken);
            }
        }

        private async Task SetActiveOperationAsync(
            string sceneId,
            ISceneOperation operation,
            CancellationToken cancellationToken)
        {
            ISceneOperation previousOperation = null;
            string previousSceneId = null;

            lock (_stateLock)
            {
                if (!string.IsNullOrEmpty(_activeSceneId) &&
                    !string.Equals(
                        _activeSceneId,
                        sceneId,
                        StringComparison.Ordinal) &&
                    _operations.TryGetValue(
                        _activeSceneId,
                        out ISceneOperation activeOperation))
                {
                    previousSceneId = _activeSceneId;
                    previousOperation = activeOperation;
                }
            }

            try
            {
                if (previousOperation != null)
                {
                    await previousOperation.ExitAsync(
                        cancellationToken);
                }

                await operation.SetAsActiveSceneAsync(
                    cancellationToken);

                await operation.EnterAsync(
                    cancellationToken);

                lock (_stateLock)
                {
                    _activeSceneId = sceneId;
                }
            }
            catch (Exception activationException)
            {
                if (previousOperation == null)
                {
                    throw;
                }

                try
                {
                    await previousOperation.SetAsActiveSceneAsync(
                        CancellationToken.None);

                    await previousOperation.EnterAsync(
                        CancellationToken.None);

                    lock (_stateLock)
                    {
                        _activeSceneId = previousSceneId;
                    }
                }
                catch (Exception rollbackException)
                {
                    throw new AggregateException(
                        $"Scene '{sceneId}' failed to enter and active scene " +
                        $"'{previousSceneId}' failed to recover.",
                        activationException,
                        rollbackException);
                }

                throw;
            }
        }

        private ISceneOperation GetRequiredOperation(
            string sceneId)
        {
            lock (_stateLock)
            {
                if (!_operations.TryGetValue(
                        sceneId,
                        out ISceneOperation operation))
                {
                    throw new InvalidOperationException(
                        $"Scene '{sceneId}' has not been loaded.");
                }

                return operation;
            }
        }

        private static void ValidateReadyForActiveScene(
            ISceneOperation operation)
        {
            if (!operation.IsContentActivated)
            {
                throw new InvalidOperationException(
                    $"Scene '{operation.SceneId}' content must be activated before it can become the active Unity scene.");
            }

            if (!operation.IsInitialized)
            {
                throw new InvalidOperationException(
                    $"Scene '{operation.SceneId}' must be initialized before it can become the active Unity scene.");
            }
        }

        private async Task<Exception> TryCleanupFailedLoadAsync(
            string sceneId)
        {
            if (!TryGetOperation(
                    sceneId,
                    out ISceneOperation operation))
            {
                return null;
            }

            try
            {
                await operation.UnloadAsync(
                    CancellationToken.None);

                lock (_stateLock)
                {
                    _operations.Remove(
                        sceneId);

                    _loadOrder.Remove(sceneId);
                }

                return null;
            }
            catch (Exception exception)
            {
                // Retain the operation so unloading can be retried later.
                return exception;
            }
        }

        private bool TryGetOperation(
            string sceneId,
            out ISceneOperation operation)
        {
            lock (_stateLock)
            {
                return _operations.TryGetValue(
                    sceneId,
                    out operation);
            }
        }

        private async Task ValidateLoadedOperationAsync(
            string requestedSceneId,
            ISceneOperation operation)
        {
            if (operation == null)
            {
                throw new InvalidOperationException(
                    $"Scene loader returned null for scene '{requestedSceneId}'.");
            }

            if (string.Equals(
                    requestedSceneId,
                    operation.SceneId,
                    StringComparison.Ordinal))
            {
                return;
            }

            InvalidOperationException validationException =
                new InvalidOperationException(
                    $"Scene loader returned operation '{operation.SceneId}' " +
                    $"for requested scene '{requestedSceneId}'.");

            try
            {
                await operation.UnloadAsync(
                    CancellationToken.None);
            }
            catch (Exception cleanupException)
            {
                // Invalid identity must not publish a loaded scene, but failed
                // cleanup still transfers resource ownership to this service.
                lock (_stateLock)
                {
                    _rejectedOperations.Add(operation);
                }

                throw new AggregateException(
                    $"Invalid scene operation '{operation.SceneId}' also " +
                    "failed to unload.",
                    validationException,
                    cleanupException);
            }

            throw validationException;
        }

        private CancellationTokenSource CreateOperationSource(
            CancellationToken cancellationToken)
        {
            ThrowIfDisposed();

            return CancellationTokenSource.CreateLinkedTokenSource(
                cancellationToken,
                _shutdownSource.Token);
        }

        public Task ShutdownAsync(
            CancellationToken cancellationToken = default)
        {
            Task shutdownTask;

            lock (_stateLock)
            {
                ThrowIfDisposed();

                if (_shutdownTask == null ||
                    _shutdownTask.IsCanceled ||
                    _shutdownTask.IsFaulted)
                {
                    _shutdownTask =
                        ShutdownOperationsAsync();
                }

                shutdownTask = _shutdownTask;
            }

            return AwaitWithCancellationAsync(
                shutdownTask,
                cancellationToken);
        }

        private async Task ShutdownOperationsAsync()
        {
            List<Exception> exceptions = null;
            try
            {
                _shutdownSource.Cancel();
            }
            catch (Exception exception)
            {
                exceptions = new List<Exception> { exception };
            }

            await _gate.WaitAsync(CancellationToken.None);

            try
            {
                List<KeyValuePair<string, ISceneOperation>> operations;
                ISceneOperation[] rejectedOperations;

                lock (_stateLock)
                {
                    rejectedOperations = _rejectedOperations.ToArray();
                    operations =
                        new List<KeyValuePair<string, ISceneOperation>>(
                            _loadOrder.Count);

                    for (int index = 0;
                         index < _loadOrder.Count;
                         index++)
                    {
                        string sceneId = _loadOrder[index];

                        if (_operations.TryGetValue(
                                sceneId,
                                out ISceneOperation operation))
                        {
                            operations.Add(
                                new KeyValuePair<string, ISceneOperation>(
                                    sceneId,
                                    operation));
                        }
                    }
                }

                bool hasPendingOperation = false;
                for (int index = rejectedOperations.Length - 1;
                     index >= 0;
                     index--)
                {
                    try
                    {
                        await rejectedOperations[index].UnloadAsync(
                            CancellationToken.None);

                        lock (_stateLock)
                        {
                            // The operation gate keeps this snapshot stable;
                            // remove by index, never by an untrusted scene ID.
                            _rejectedOperations.RemoveAt(index);
                        }
                    }
                    catch (Exception exception)
                    {
                        if (exceptions == null)
                        {
                            exceptions = new List<Exception>();
                        }

                        exceptions.Add(exception);
                        hasPendingOperation = true;
                        break;
                    }
                }

                for (int index = operations.Count - 1;
                     !hasPendingOperation && index >= 0;
                     index--)
                {
                    KeyValuePair<string, ISceneOperation> entry =
                        operations[index];

                    try
                    {
                        await entry.Value.UnloadAsync(
                            CancellationToken.None);

                        lock (_stateLock)
                        {
                            _operations.Remove(entry.Key);
                            _loadOrder.Remove(entry.Key);

                            if (string.Equals(
                                    _activeSceneId,
                                    entry.Key,
                                    StringComparison.Ordinal))
                            {
                                _activeSceneId = null;
                            }
                        }
                    }
                    catch (Exception exception)
                    {
                        if (exceptions == null)
                        {
                            exceptions = new List<Exception>();
                        }

                        exceptions.Add(exception);
                        // Preserve earlier scene dependencies until this owner releases.
                        break;
                    }
                }

                if (exceptions != null)
                {
                    throw new AggregateException(
                        "Scene cancellation or cleanup failed during application shutdown.",
                        exceptions);
                }
            }
            finally
            {
                _gate.Release();
            }
        }

        private static async Task AwaitWithCancellationAsync(
            Task task,
            CancellationToken cancellationToken)
        {
            if (!cancellationToken.CanBeCanceled ||
                task.IsCompleted)
            {
                await task;
                return;
            }

            cancellationToken.ThrowIfCancellationRequested();

            TaskCompletionSource<bool> cancellation =
                new TaskCompletionSource<bool>(
                    TaskCreationOptions.RunContinuationsAsynchronously);

            using (cancellationToken.Register(
                       state =>
                           ((TaskCompletionSource<bool>)state)
                           .TrySetResult(true),
                       cancellation))
            {
                Task completed = await Task.WhenAny(
                    task,
                    cancellation.Task);

                if (!ReferenceEquals(completed, task))
                {
                    throw new OperationCanceledException(
                        cancellationToken);
                }
            }

            await task;
        }

        private static void ValidateSceneId(
            string sceneId)
        {
            if (string.IsNullOrWhiteSpace(
                    sceneId))
            {
                throw new ArgumentException(
                    "Scene id cannot be empty.",
                    nameof(sceneId));
            }
        }

        private void ThrowIfDisposed()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(
                    nameof(SceneService));
            }
        }

        public void Dispose()
        {
            lock (_stateLock)
            {
                if (_disposed)
                {
                    return;
                }

                if (_shutdownTask != null &&
                    !_shutdownTask.IsCompleted)
                {
                    throw new InvalidOperationException(
                        "Scene service shutdown is still running. Await " +
                        "ShutdownAsync before disposing the service.");
                }

                if (_operations.Count > 0 || _rejectedOperations.Count > 0)
                {
                    throw new InvalidOperationException(
                        "Scene service still owns loaded scenes. Await a " +
                        "successful ShutdownAsync before disposing the service.");
                }

                _disposed = true;
                _operations.Clear();
                _loadOrder.Clear();
                _activeSceneId = null;
            }

            _shutdownSource.Cancel();
            _shutdownSource.Dispose();
            _gate.Dispose();
        }
    }
}
