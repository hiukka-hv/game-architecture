using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.Scene
{
    // Load and unload bodies run under the exclusive gate; failed loads are cleaned up before the failure is rethrown.
    internal sealed partial class SceneService
    {
        private async Task LoadCoreAsync(SceneRequest request, CancellationToken operationToken)
        {
            operationToken.ThrowIfCancellationRequested();

            bool ownsOperationForCleanup = false;

            try
            {
                if (TryGetOperation(request.SceneId, out ISceneOperation existingOperation))
                {
                    if (request.ActivateOnLoad)
                    {
                        await PrepareOperationAsync(existingOperation, request.SetActiveScene, operationToken);
                    }

                    return;
                }

                SceneDefinition definition = _registry.Get(request.SceneId);
                ISceneOperation operation;

                if (request.Progress != null &&
                    _loader is IProgressSceneLoader progressLoader)
                {
                    operation = await progressLoader.LoadAsync(definition, request.Progress, operationToken);
                }
                else
                {
                    operation = await _loader.LoadAsync(definition, operationToken);
                }

                await ValidateLoadedOperationAsync(request.SceneId, operation);

                lock (_stateLock)
                {
                    _operations.Add(request.SceneId, operation);
                    _loadOrder.Add(request.SceneId);
                }

                ownsOperationForCleanup = true;
                operationToken.ThrowIfCancellationRequested();

                if (!request.ActivateOnLoad)
                {
                    return;
                }

                await PrepareOperationAsync(operation, request.SetActiveScene, operationToken);
            }
            catch (Exception loadException)
            {
                if (ownsOperationForCleanup)
                {
                    Exception cleanupException = await TryCleanupFailedLoadAsync(request.SceneId);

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
        }

        private async Task UnloadCoreAsync(string sceneId, CancellationToken operationToken)
        {
            if (!TryGetOperation(sceneId, out ISceneOperation operation))
            {
                return;
            }

            SceneDefinition definition = _registry.Get(sceneId);

            if (definition.Persistent)
            {
                throw new InvalidOperationException(
                    $"Persistent scene '{sceneId}' cannot be unloaded during application flow.");
            }

            await operation.UnloadAsync(operationToken);

            lock (_stateLock)
            {
                _operations.Remove(sceneId);
                _loadOrder.Remove(sceneId);

                if (string.Equals(_activeSceneId, sceneId, StringComparison.Ordinal))
                {
                    _activeSceneId = null;
                }
            }
        }

        private async Task PrepareOperationAsync(
            ISceneOperation operation,
            bool setAsActiveScene,
            CancellationToken cancellationToken)
        {
            await operation.ActivateContentAsync(cancellationToken);

            if (!operation.IsInitialized)
            {
                throw new InvalidOperationException(
                    $"Scene '{operation.SceneId}' was activated but its root was not initialized.");
            }

            if (setAsActiveScene)
            {
                await SetActiveOperationAsync(operation.SceneId, operation, cancellationToken);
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
                    await previousOperation.ExitAsync(cancellationToken);
                }

                await operation.SetAsActiveSceneAsync(cancellationToken);

                await operation.EnterAsync(cancellationToken);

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
                    await previousOperation.SetAsActiveSceneAsync(CancellationToken.None);

                    await previousOperation.EnterAsync(CancellationToken.None);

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
    }
}
