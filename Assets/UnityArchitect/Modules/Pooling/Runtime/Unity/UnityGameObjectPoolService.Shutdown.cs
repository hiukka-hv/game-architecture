using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using UnityArchitect.Core.Application;
using UnityArchitect.Platforms.Unity.Lifecycle;
using UnityArchitect.Platforms.Unity.Scene;
using static UnityArchitect.Core.Async.ExceptionCollector;

namespace UnityArchitect.Platforms.Unity.Pooling
{
    internal sealed partial class UnityGameObjectPoolService
    {
        public Task ReleaseAllAsync(CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();
            return ReleaseAllCoreAsync(cancellationToken);
        }

        public Task ShutdownAsync(CancellationToken cancellationToken = default)
        {
            return ShutdownCoreAsync();
        }

        UniTask ISceneServiceLifetime.InitializeAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            ThrowIfUnavailable();
            return UniTask.CompletedTask;
        }

        UniTask ISceneServiceLifetime.ShutdownAsync(CancellationToken cancellationToken)
        {
            return ShutdownCoreAsync().AsUniTask();
        }

        public void Dispose()
        {
            if (Interlocked.CompareExchange(ref _disposeState, 1, 0) != 0)
            {
                return;
            }

            Interlocked.Exchange(ref _shutdownState, 1);
            DetachLowMemory();

            bool creationEntered = _creationGate.Wait(0);
            if (!creationEntered)
            {
                Volatile.Write(ref _disposeState, 0);
                throw new InvalidOperationException("GameObject pool disposal requires completed async shutdown.");
            }

            bool stateEntered = false;
            PoolEntry[] entries = Array.Empty<PoolEntry>();
            List<Exception> exceptions = null;

            try
            {
                stateEntered = _stateGate.Wait(0);
                if (!stateEntered)
                {
                    Volatile.Write(ref _disposeState, 0);
                    throw new InvalidOperationException(
                        "GameObject pool disposal requires completed state operations.");
                }

                entries = RemoveAllEntriesLocked();
            }
            finally
            {
                if (stateEntered)
                {
                    _stateGate.Release();
                }

                _creationGate.Release();
            }

            try
            {
                ReleaseEntries(entries);
            }
            catch (Exception exception)
            {
                AddException(ref exceptions, exception);
            }

            try
            {
                DestroyPoolRoot();
            }
            catch (Exception exception)
            {
                AddException(ref exceptions, exception);
            }

            _stateGate.Dispose();
            _creationGate.Dispose();

            if (exceptions != null)
            {
                throw new AggregateException("GameObject pool disposal completed with errors.", exceptions);
            }
        }

        private async Task ShutdownCoreAsync()
        {
            Interlocked.Exchange(ref _shutdownState, 1);
            DetachLowMemory();
            await ReleaseAllCoreAsync(CancellationToken.None);
        }

        private async Task ReleaseAllCoreAsync(CancellationToken cancellationToken)
        {
            PoolEntry[] entries;

            await _creationGate.WaitAsync(cancellationToken);

            try
            {
                await _stateGate.WaitAsync(cancellationToken);

                try
                {
                    entries = RemoveAllEntriesLocked();
                }
                finally
                {
                    _stateGate.Release();
                }

                await ReleaseEntriesAsync(entries);
            }
            finally
            {
                _creationGate.Release();
            }
        }
    }
}
