using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityArchitect.Core.Application;
using UnityArchitect.Platforms.Unity.Lifecycle;
using UnityArchitect.Platforms.Unity.Resource;
using UnityArchitect.Platforms.Unity.Scene;
using UnityArchitect.Systems.Threading;

namespace UnityArchitect.Platforms.Unity.Pooling
{
    internal sealed partial class UnityGameObjectPoolService :
        IUnityGameObjectPoolService,
        IApplicationShutdownHandler,
        ISceneServiceLifetime,
        IDisposable
    {
        private readonly IUnityResourceService _resources;
        private readonly IMainThreadDispatcher _dispatcher;
        private readonly Transform _poolRoot;
        private readonly SemaphoreSlim _stateGate = new SemaphoreSlim(1, 1);
        private readonly SemaphoreSlim _creationGate = new SemaphoreSlim(1, 1);
        private readonly Dictionary<string, PoolBucket> _pools =
            new Dictionary<string, PoolBucket>(StringComparer.Ordinal);
        private readonly Dictionary<GameObject, PoolEntry> _owners =
            new Dictionary<GameObject, PoolEntry>(GameObjectReferenceComparer.Instance);

        private int _poolCount;
        private int _instanceCount;
        private int _shutdownState;
        private IUnityLifecycle _lifecycle;
        private int _disposeState;

        public int PoolCount =>
            Volatile.Read(ref _poolCount);

        public int InstanceCount =>
            Volatile.Read(ref _instanceCount);

        public UnityGameObjectPoolService(
            IUnityResourceService resources,
            IMainThreadDispatcher dispatcher,
            Transform applicationRoot)
            : this(resources, dispatcher, applicationRoot, null)
        {
        }

        /// <param name="lifecycle">
        /// Optional. When present, idle instances of every key are released on the
        /// operating system's low-memory warning (Application Flow §7); rented
        /// instances are never touched.
        /// </param>
        public UnityGameObjectPoolService(
            IUnityResourceService resources,
            IMainThreadDispatcher dispatcher,
            Transform applicationRoot,
            IUnityLifecycle lifecycle)
        {
            _resources = resources
                ?? throw new ArgumentNullException(nameof(resources));
            _dispatcher = dispatcher
                ?? throw new ArgumentNullException(nameof(dispatcher));

            if (applicationRoot == null)
            {
                throw new ArgumentNullException(nameof(applicationRoot));
            }

            if (!_dispatcher.IsMainThread)
            {
                throw new InvalidOperationException("GameObject pool must be created on the Unity main thread.");
            }

            GameObject root = new GameObject("[Unity Architect Pools]");
            root.transform.SetParent(applicationRoot, false);
            root.SetActive(false);
            _poolRoot = root.transform;

            if (lifecycle != null)
            {
                _lifecycle = lifecycle;
                lifecycle.LowMemory += OnLowMemory;
            }
        }

        private void OnLowMemory()
        {
            if (Volatile.Read(ref _shutdownState) != 0)
            {
                return;
            }

            _ = ReleaseIdleOnLowMemoryAsync();
        }

        private async Task ReleaseIdleOnLowMemoryAsync()
        {
            // Event boundary: every failure is caught here, so the discarded task
            // never faults unobserved.
            try
            {
                await ClearAllInactiveAsync();
            }
            catch (Exception exception)
            {
                if (Volatile.Read(ref _shutdownState) != 0)
                {
                    return; // Shutdown won the race and releases everything.
                }

                UnityEngine.Debug.LogException(
                    new InvalidOperationException(
                        "GameObject pool failed to release idle instances on a " +
                        "low-memory warning.",
                        exception));
            }
        }

        /// <summary>Releases the idle instances of every key; rented instances stay with their callers.</summary>
        internal async Task ClearAllInactiveAsync(CancellationToken cancellationToken = default)
        {
            string[] keys;

            await _stateGate.WaitAsync(cancellationToken);

            try
            {
                ThrowIfUnavailable();
                keys = new string[_pools.Count];
                _pools.Keys.CopyTo(keys, 0);
            }
            finally
            {
                _stateGate.Release();
            }

            for (int index = 0; index < keys.Length; index++)
            {
                await ClearInactiveAsync(keys[index], cancellationToken);
            }
        }

        private void DetachLowMemory()
        {
            IUnityLifecycle lifecycle =
                Interlocked.Exchange(ref _lifecycle, null);

            if (lifecycle != null)
            {
                lifecycle.LowMemory -= OnLowMemory;
            }
        }

        public async Task PreloadAsync(
            string key,
            int count,
            int maximumRetained = IUnityGameObjectPoolService.DefaultMaximumRetained,
            CancellationToken cancellationToken = default)
        {
            key = RequireKey(key);
            ValidateMaximumRetained(maximumRetained);

            if (count < 0 || count > maximumRetained)
            {
                throw new ArgumentOutOfRangeException(nameof(count));
            }

            if (count == 0)
            {
                return;
            }

            await _creationGate.WaitAsync(cancellationToken);

            try
            {
                while (true)
                {
                    PoolBucket bucket;

                    await _stateGate.WaitAsync(cancellationToken);

                    try
                    {
                        ThrowIfUnavailable();
                        bucket = GetOrCreateBucketLocked(key, maximumRetained);

                        if (bucket.Inactive.Count >= count)
                        {
                            return;
                        }
                    }
                    finally
                    {
                        _stateGate.Release();
                    }

                    await CreateInactiveEntryAsync(key, bucket, count, cancellationToken);
                }
            }
            catch
            {
                await RemoveEmptyBucketAsync(key);
                throw;
            }
            finally
            {
                _creationGate.Release();
            }
        }

        public Task<GameObject> RentAsync(
            string key,
            Transform parent = null,
            int maximumRetained = IUnityGameObjectPoolService.DefaultMaximumRetained,
            CancellationToken cancellationToken = default)
        {
            return RentInternalAsync(key, parent, maximumRetained, true, cancellationToken);
        }

        public Task<GameObject> RentInactiveAsync(
            string key,
            Transform parent = null,
            int maximumRetained = IUnityGameObjectPoolService.DefaultMaximumRetained,
            CancellationToken cancellationToken = default)
        {
            return RentInternalAsync(key, parent, maximumRetained, false, cancellationToken);
        }

        public bool TryRent(
            string key,
            out GameObject instance,
            Transform parent = null,
            int maximumRetained = IUnityGameObjectPoolService.DefaultMaximumRetained,
            bool activateOnRent = true)
        {
            key = RequireKey(key);
            ValidateMaximumRetained(maximumRetained);
            RequireMainThread(nameof(TryRent));
            instance = null;

            if (!_stateGate.Wait(0))
            {
                return false;
            }

            try
            {
                ThrowIfUnavailable();

                if (!_pools.TryGetValue(key, out PoolBucket bucket))
                {
                    return false;
                }

                EnsureMaximumRetainedLocked(bucket, maximumRetained);

                while (bucket.Inactive.Count > 0)
                {
                    GameObject candidate = bucket.Inactive.Pop();
                    bucket.InactiveLookup.Remove(candidate);

                    if (!_owners.TryGetValue(candidate, out PoolEntry entry))
                    {
                        throw new InvalidOperationException(
                            $"Pool '{key}' lost ownership of an inactive instance.");
                    }

                    if (candidate == null)
                    {
                        DetachEntryLocked(entry);
                        entry.Handle.Release();
                        continue;
                    }

                    try
                    {
                        ConfigureRentedInstance(candidate, parent, activateOnRent);
                        ThrowIfUnavailable();
                        instance = candidate;
                        return true;
                    }
                    catch (Exception rentException)
                    {
                        try
                        {
                            RestoreInactiveEntry(entry);
                        }
                        catch (Exception cleanupException)
                        {
                            throw new AggregateException(
                                "Renting and restoring a pooled instance " +
                                "both failed.",
                                rentException,
                                cleanupException);
                        }

                        throw;
                    }
                }

                RemoveBucketIfEmptyLocked(bucket);
                return false;
            }
            finally
            {
                _stateGate.Release();
            }
        }

        public bool TryReturn(GameObject instance)
        {
            if (ReferenceEquals(instance, null))
            {
                throw new ArgumentNullException(nameof(instance));
            }

            RequireMainThread(nameof(TryReturn));

            if (!_stateGate.Wait(0))
            {
                return false;
            }

            try
            {
                ThrowIfUnavailable();

                PoolEntry entry = GetReturnableEntryLocked(instance);
                IUnityResourceInstanceHandle releaseHandle;

                if (instance == null)
                {
                    DetachEntryLocked(entry);
                    releaseHandle = entry.Handle;
                }
                else
                {
                    ConfigureInactiveInstance(instance);
                    releaseHandle = RetainOrDetachLocked(entry);
                }

                releaseHandle?.Release();
                return true;
            }
            finally
            {
                _stateGate.Release();
            }
        }

        private async Task<GameObject> RentInternalAsync(
            string key,
            Transform parent,
            int maximumRetained,
            bool activateOnRent,
            CancellationToken cancellationToken)
        {
            key = RequireKey(key);
            ValidateMaximumRetained(maximumRetained);

            GameObject existing = await TryRentInactiveAsync(
                key,
                parent,
                maximumRetained,
                activateOnRent,
                cancellationToken);

            if (existing != null)
            {
                return existing;
            }

            await _creationGate.WaitAsync(cancellationToken);

            try
            {
                existing = await TryRentInactiveAsync(key, parent, maximumRetained, activateOnRent, cancellationToken);

                if (existing != null)
                {
                    return existing;
                }

                return await CreateRentedEntryAsync(key, parent, maximumRetained, activateOnRent, cancellationToken);
            }
            catch
            {
                await RemoveEmptyBucketAsync(key);
                throw;
            }
            finally
            {
                _creationGate.Release();
            }
        }

        public async Task ReturnAsync(GameObject instance, CancellationToken cancellationToken = default)
        {
            if (ReferenceEquals(instance, null))
            {
                throw new ArgumentNullException(nameof(instance));
            }

            IUnityResourceInstanceHandle releaseHandle = null;

            await _stateGate.WaitAsync(cancellationToken);

            try
            {
                ThrowIfUnavailable();

                PoolEntry entry = GetReturnableEntryLocked(instance);

                if (instance == null)
                {
                    DetachEntryLocked(entry);
                    releaseHandle = entry.Handle;
                }
                else
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    await _dispatcher.InvokeAsync(() => ConfigureInactiveInstance(instance), CancellationToken.None);

                    releaseHandle = RetainOrDetachLocked(entry);
                }
            }
            finally
            {
                _stateGate.Release();
            }

            await ReleaseHandleAsync(releaseHandle);
        }

        public async Task ClearInactiveAsync(string key, CancellationToken cancellationToken = default)
        {
            key = RequireKey(key);
            PoolEntry[] entries = Array.Empty<PoolEntry>();

            await _creationGate.WaitAsync(cancellationToken);

            try
            {
                await _stateGate.WaitAsync(cancellationToken);

                try
                {
                    ThrowIfUnavailable();

                    if (!_pools.TryGetValue(key, out PoolBucket bucket))
                    {
                        return;
                    }

                    entries = RemoveInactiveEntriesLocked(bucket);

                    if (bucket.All.Count == 0)
                    {
                        _pools.Remove(key);
                        UpdatePoolCountLocked();
                    }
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
