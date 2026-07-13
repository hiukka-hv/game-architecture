using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.Scene
{
    internal sealed class SceneService :
        ISceneService,
        IDisposable
    {
        private readonly SceneRegistry _registry;
        private readonly ISceneLoader _loader;

        private readonly Dictionary<string, ISceneOperation>
            _operations;

        private readonly SemaphoreSlim _gate;
        private readonly CancellationTokenSource _shutdownSource;
        private readonly object _stateLock;

        private volatile bool _disposed;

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

            _gate =
                new SemaphoreSlim(1, 1);

            _shutdownSource =
                new CancellationTokenSource();

            _stateLock = new object();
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

                bool cleanupOperationOnFailure = false;

                try
                {
                    ThrowIfDisposed();

                    if (TryGetOperation(
                            request.SceneId,
                            out ISceneOperation existingOperation))
                    {
                        if (request.ActivateOnLoad)
                        {
                            cleanupOperationOnFailure = true;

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

                    ISceneOperation operation =
                        await _loader.LoadAsync(
                            definition,
                            operationToken);

                    await ValidateLoadedOperationAsync(
                        request.SceneId,
                        operation);

                    lock (_stateLock)
                    {
                        _operations.Add(
                            request.SceneId,
                            operation);
                    }

                    cleanupOperationOnFailure = true;

                    if (!request.ActivateOnLoad)
                    {
                        return;
                    }

                    await PrepareOperationAsync(
                        operation,
                        request.SetActiveScene,
                        operationToken);
                }
                catch
                {
                    if (cleanupOperationOnFailure)
                    {
                        await CleanupFailedLoadAsync(
                            request.SceneId);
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

                    await operation.SetAsActiveSceneAsync(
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
                    }
                }
                finally
                {
                    _gate.Release();
                }
            }
        }

        private static async Task PrepareOperationAsync(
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
                await operation.SetAsActiveSceneAsync(
                    cancellationToken);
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

        private async Task CleanupFailedLoadAsync(
            string sceneId)
        {
            if (!TryGetOperation(
                    sceneId,
                    out ISceneOperation operation))
            {
                return;
            }

            try
            {
                await operation.UnloadAsync(
                    CancellationToken.None);

                lock (_stateLock)
                {
                    _operations.Remove(
                        sceneId);
                }
            }
            catch
            {
                // Preserve the original load exception and retain the
                // operation so unloading can be retried later.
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

        private static async Task ValidateLoadedOperationAsync(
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

            try
            {
                await operation.UnloadAsync(
                    CancellationToken.None);
            }
            catch
            {
                // Preserve the invalid loader result exception.
            }

            throw new InvalidOperationException(
                $"Scene loader returned operation '{operation.SceneId}' " +
                $"for requested scene '{requestedSceneId}'.");
        }

        private CancellationTokenSource CreateOperationSource(
            CancellationToken cancellationToken)
        {
            ThrowIfDisposed();

            return CancellationTokenSource.CreateLinkedTokenSource(
                cancellationToken,
                _shutdownSource.Token);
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
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _shutdownSource.Cancel();
        }
    }
}
