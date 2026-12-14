using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityArchitect.Core.Application;

namespace UnityArchitect.Systems.Scene
{
    internal sealed partial class SceneService :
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

        public SceneService(SceneRegistry registry, ISceneLoader loader)
        {
            _registry = registry
                ?? throw new ArgumentNullException(nameof(registry));

            _loader = loader
                ?? throw new ArgumentNullException(nameof(loader));

            _operations =
                new Dictionary<string, ISceneOperation>(StringComparer.Ordinal);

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

        public bool IsLoaded(string sceneId)
        {
            ThrowIfDisposed();
            ValidateSceneId(sceneId);

            lock (_stateLock)
            {
                return _operations.ContainsKey(sceneId);
            }
        }

        public bool IsContentActivated(string sceneId)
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

        public bool IsInitialized(string sceneId)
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

        public bool IsEntered(string sceneId)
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

        public async Task LoadAsync(SceneRequest request, CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();

            if (request == null)
            {
                throw new ArgumentNullException(nameof(request));
            }

            await RunExclusiveAsync(cancellationToken, token => LoadCoreAsync(request, token));
        }

        public async Task ActivateContentAsync(string sceneId, CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();
            ValidateSceneId(sceneId);

            await RunExclusiveAsync(
                cancellationToken,
                token => GetRequiredOperation(sceneId).ActivateContentAsync(token));
        }

        public async Task SetAsActiveSceneAsync(string sceneId, CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();
            ValidateSceneId(sceneId);

            await RunExclusiveAsync(
                cancellationToken,
                token =>
                {
                    ISceneOperation operation = GetRequiredOperation(sceneId);
                    ValidateReadyForActiveScene(operation);
                    return SetActiveOperationAsync(sceneId, operation, token);
                });
        }

        public async Task PrepareAsync(
            string sceneId,
            bool setAsActiveScene,
            CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();
            ValidateSceneId(sceneId);

            await RunExclusiveAsync(
                cancellationToken,
                token => PrepareOperationAsync(GetRequiredOperation(sceneId), setAsActiveScene, token));
        }

        public async Task UnloadAsync(string sceneId, CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();
            ValidateSceneId(sceneId);

            await RunExclusiveAsync(cancellationToken, token => UnloadCoreAsync(sceneId, token));
        }

        // Runs one operation at a time. Shutdown cancels the token, and state changes are published after the gate
        // is released so observers never run while the service is locked.
        private async Task RunExclusiveAsync(CancellationToken cancellationToken, Func<CancellationToken, Task> body)
        {
            try
            {
                using (CancellationTokenSource operationSource = CreateOperationSource(cancellationToken))
                {
                    await _gate.WaitAsync(operationSource.Token);

                    try
                    {
                        ThrowIfDisposed();
                        await body(operationSource.Token);
                    }
                    finally
                    {
                        _gate.Release();
                    }
                }
            }
            finally
            {
                PublishChanges();
            }
        }

        private ISceneOperation GetRequiredOperation(string sceneId)
        {
            lock (_stateLock)
            {
                if (!_operations.TryGetValue(sceneId, out ISceneOperation operation))
                {
                    throw new InvalidOperationException(
                        $"Scene '{sceneId}' has not been loaded.");
                }

                return operation;
            }
        }

        private static void ValidateReadyForActiveScene(ISceneOperation operation)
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

        private async Task<Exception> TryCleanupFailedLoadAsync(string sceneId)
        {
            if (!TryGetOperation(sceneId, out ISceneOperation operation))
            {
                return null;
            }

            try
            {
                await operation.UnloadAsync(CancellationToken.None);

                lock (_stateLock)
                {
                    _operations.Remove(sceneId);

                    _loadOrder.Remove(sceneId);
                }

                return null;
            }
            catch (Exception exception)
            {
                return exception;
            }
        }

        private bool TryGetOperation(string sceneId, out ISceneOperation operation)
        {
            lock (_stateLock)
            {
                return _operations.TryGetValue(sceneId, out operation);
            }
        }

        private async Task ValidateLoadedOperationAsync(string requestedSceneId, ISceneOperation operation)
        {
            if (operation == null)
            {
                throw new InvalidOperationException(
                    $"Scene loader returned null for scene '{requestedSceneId}'.");
            }

            if (string.Equals(requestedSceneId, operation.SceneId, StringComparison.Ordinal))
            {
                return;
            }

            InvalidOperationException validationException =
                new InvalidOperationException(
                    $"Scene loader returned operation '{operation.SceneId}' " +
                    $"for requested scene '{requestedSceneId}'.");

            try
            {
                await operation.UnloadAsync(CancellationToken.None);
            }
            catch (Exception cleanupException)
            {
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

        private CancellationTokenSource CreateOperationSource(CancellationToken cancellationToken)
        {
            ThrowIfDisposed();

            return CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _shutdownSource.Token);
        }

        private static async Task AwaitWithCancellationAsync(Task task, CancellationToken cancellationToken)
        {
            if (!cancellationToken.CanBeCanceled ||
                task.IsCompleted)
            {
                await task;
                return;
            }

            cancellationToken.ThrowIfCancellationRequested();

            TaskCompletionSource<bool> cancellation =
                new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

            using (cancellationToken.Register(
                       state =>
                           ((TaskCompletionSource<bool>)state)
                           .TrySetResult(true),
                       cancellation))
            {
                Task completed = await Task.WhenAny(task, cancellation.Task);

                if (!ReferenceEquals(completed, task))
                {
                    ObserveFaultAsync(task);

                    throw new OperationCanceledException(cancellationToken);
                }
            }

            await task;
        }

        private static void ObserveFaultAsync(Task task)
        {
            task.ContinueWith(
                static completed => _ = completed.Exception,
                TaskContinuationOptions.OnlyOnFaulted |
                TaskContinuationOptions.ExecuteSynchronously);
        }

        private static void ValidateSceneId(string sceneId)
        {
            if (string.IsNullOrWhiteSpace(sceneId))
            {
                throw new ArgumentException("Scene id cannot be empty.", nameof(sceneId));
            }
        }

        private void ThrowIfDisposed()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(SceneService));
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
