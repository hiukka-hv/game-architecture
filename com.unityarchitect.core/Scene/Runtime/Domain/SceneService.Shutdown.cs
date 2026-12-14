using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.Scene
{
    // Orderly shutdown: cancels operations, then unloads rejected and loaded scenes, collecting every failure.
    internal sealed partial class SceneService
    {
        public Task ShutdownAsync(CancellationToken cancellationToken = default)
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

            return AwaitWithCancellationAsync(shutdownTask, cancellationToken);
        }

        private async Task ShutdownOperationsAsync()
        {
            var exceptions = new List<Exception>();
            try
            {
                _shutdownSource.Cancel();
            }
            catch (Exception exception)
            {
                exceptions.Add(exception);
            }

            await _gate.WaitAsync(CancellationToken.None);

            try
            {
                // Rejected operations unload first; the first failure stops cleanup so it can be retried.
                bool failed = await UnloadRejectedOperationsAsync(exceptions);

                if (!failed)
                {
                    await UnloadLoadedOperationsAsync(exceptions);
                }

                if (exceptions.Count > 0)
                {
                    throw new AggregateException(
                        "Scene cancellation or cleanup failed during application shutdown.",
                        exceptions);
                }
            }
            finally
            {
                _gate.Release();
                PublishChanges();
            }
        }

        private async Task<bool> UnloadRejectedOperationsAsync(List<Exception> exceptions)
        {
            ISceneOperation[] rejectedOperations;

            lock (_stateLock)
            {
                rejectedOperations = _rejectedOperations.ToArray();
            }

            for (int index = rejectedOperations.Length - 1; index >= 0; index--)
            {
                try
                {
                    await rejectedOperations[index].UnloadAsync(CancellationToken.None);

                    lock (_stateLock)
                    {
                        _rejectedOperations.RemoveAt(index);
                    }
                }
                catch (Exception exception)
                {
                    exceptions.Add(exception);
                    return true;
                }
            }

            return false;
        }

        private async Task UnloadLoadedOperationsAsync(List<Exception> exceptions)
        {
            List<KeyValuePair<string, ISceneOperation>> operations;

            lock (_stateLock)
            {
                operations = new List<KeyValuePair<string, ISceneOperation>>(_loadOrder.Count);

                for (int index = 0; index < _loadOrder.Count; index++)
                {
                    string sceneId = _loadOrder[index];

                    if (_operations.TryGetValue(sceneId, out ISceneOperation operation))
                    {
                        operations.Add(new KeyValuePair<string, ISceneOperation>(sceneId, operation));
                    }
                }
            }

            for (int index = operations.Count - 1; index >= 0; index--)
            {
                KeyValuePair<string, ISceneOperation> entry = operations[index];

                try
                {
                    await entry.Value.UnloadAsync(CancellationToken.None);

                    lock (_stateLock)
                    {
                        _operations.Remove(entry.Key);
                        _loadOrder.Remove(entry.Key);

                        if (string.Equals(_activeSceneId, entry.Key, StringComparison.Ordinal))
                        {
                            _activeSceneId = null;
                        }
                    }
                }
                catch (Exception exception)
                {
                    exceptions.Add(exception);
                    return;
                }
            }
        }
    }
}
