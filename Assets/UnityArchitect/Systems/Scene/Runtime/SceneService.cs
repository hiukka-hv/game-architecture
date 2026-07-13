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

        private bool _disposed;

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
        }

        public bool IsLoaded(
            string sceneId)
        {
            ValidateSceneId(sceneId);

            return _operations.ContainsKey(
                sceneId);
        }

        public bool IsContentActivated(
            string sceneId)
        {
            ValidateSceneId(sceneId);

            return _operations.TryGetValue(
                       sceneId,
                       out ISceneOperation operation) &&
                   operation.IsContentActivated;
        }

        public bool IsInitialized(
            string sceneId)
        {
            ValidateSceneId(sceneId);

            return _operations.TryGetValue(
                       sceneId,
                       out ISceneOperation operation) &&
                   operation.IsInitialized;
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

            await _gate.WaitAsync(
                cancellationToken);

            try
            {
                if (_operations.ContainsKey(
                        request.SceneId))
                {
                    return;
                }

                SceneDefinition definition =
                    _registry.Get(
                        request.SceneId);

                ISceneOperation operation =
                    await _loader.LoadAsync(
                        definition,
                        cancellationToken);

                if (operation == null)
                {
                    throw new InvalidOperationException(
                        $"Scene loader returned null for scene '{request.SceneId}'.");
                }

                _operations.Add(
                    request.SceneId,
                    operation);

                if (!request.ActivateOnLoad)
                {
                    return;
                }

                await PrepareOperationAsync(
                    operation,
                    request.SetActiveScene,
                    cancellationToken);
            }
            catch
            {
                await CleanupFailedLoadAsync(
                    request.SceneId);

                throw;
            }
            finally
            {
                _gate.Release();
            }
        }

        public async Task ActivateContentAsync(
            string sceneId,
            CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();
            ValidateSceneId(sceneId);

            await _gate.WaitAsync(
                cancellationToken);

            try
            {
                ISceneOperation operation =
                    GetRequiredOperation(
                        sceneId);

                await operation.ActivateContentAsync(
                    cancellationToken);
            }
            finally
            {
                _gate.Release();
            }
        }

        public async Task SetAsActiveSceneAsync(
            string sceneId,
            CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();
            ValidateSceneId(sceneId);

            await _gate.WaitAsync(
                cancellationToken);

            try
            {
                ISceneOperation operation =
                    GetRequiredOperation(
                        sceneId);

                ValidateReadyForActiveScene(
                    operation);

                await operation.SetAsActiveSceneAsync(
                    cancellationToken);
            }
            finally
            {
                _gate.Release();
            }
        }

        public async Task PrepareAsync(
            string sceneId,
            bool setAsActiveScene,
            CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();
            ValidateSceneId(sceneId);

            await _gate.WaitAsync(
                cancellationToken);

            try
            {
                ISceneOperation operation =
                    GetRequiredOperation(
                        sceneId);

                await PrepareOperationAsync(
                    operation,
                    setAsActiveScene,
                    cancellationToken);
            }
            finally
            {
                _gate.Release();
            }
        }

        public async Task UnloadAsync(
            string sceneId,
            CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();
            ValidateSceneId(sceneId);

            await _gate.WaitAsync(
                cancellationToken);

            try
            {
                if (!_operations.TryGetValue(
                        sceneId,
                        out ISceneOperation operation))
                {
                    return;
                }

                await operation.UnloadAsync(
                    cancellationToken);

                _operations.Remove(
                    sceneId);
            }
            finally
            {
                _gate.Release();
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
            if (!_operations.TryGetValue(
                    sceneId,
                    out ISceneOperation operation))
            {
                throw new InvalidOperationException(
                    $"Scene '{sceneId}' has not been loaded.");
            }

            return operation;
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
            if (!_operations.TryGetValue(
                    sceneId,
                    out ISceneOperation operation))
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
                // Preserve the original load exception.
            }

            _operations.Remove(
                sceneId);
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
            _gate.Dispose();
        }
    }
}