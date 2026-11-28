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
    internal sealed class UnityGameObjectPoolService :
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
                throw new InvalidOperationException(
                    "GameObject pool must be created on the Unity main thread.");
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
        internal async Task ClearAllInactiveAsync(
            CancellationToken cancellationToken = default)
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
                        bucket = GetOrCreateBucketLocked(
                            key,
                            maximumRetained);

                        if (bucket.Inactive.Count >= count)
                        {
                            return;
                        }
                    }
                    finally
                    {
                        _stateGate.Release();
                    }

                    await CreateInactiveEntryAsync(
                        key,
                        bucket,
                        count,
                        cancellationToken);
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
            return RentInternalAsync(
                key,
                parent,
                maximumRetained,
                true,
                cancellationToken);
        }

        public Task<GameObject> RentInactiveAsync(
            string key,
            Transform parent = null,
            int maximumRetained = IUnityGameObjectPoolService.DefaultMaximumRetained,
            CancellationToken cancellationToken = default)
        {
            return RentInternalAsync(
                key,
                parent,
                maximumRetained,
                false,
                cancellationToken);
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
                        RemoveEntryLocked(entry);
                        RemoveBucketIfEmptyLocked(bucket);
                        entry.Handle.Release();
                        continue;
                    }

                    try
                    {
                        ConfigureRentedInstance(
                            candidate,
                            parent,
                            activateOnRent);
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

                if (!_owners.TryGetValue(instance, out PoolEntry entry))
                {
                    throw new InvalidOperationException(
                        "The GameObject does not belong to this pool service.");
                }

                PoolBucket bucket = entry.Owner;

                if (bucket.InactiveLookup.Contains(instance))
                {
                    throw new InvalidOperationException(
                        "The GameObject has already been returned.");
                }

                IUnityResourceInstanceHandle releaseHandle = null;

                if (instance == null)
                {
                    RemoveEntryLocked(entry);
                    RemoveBucketIfEmptyLocked(bucket);
                    releaseHandle = entry.Handle;
                }
                else
                {
                    ConfigureInactiveInstance(instance);

                    if (bucket.Inactive.Count < bucket.MaximumRetained)
                    {
                        AddInactiveLocked(entry);
                    }
                    else
                    {
                        RemoveEntryLocked(entry);
                        RemoveBucketIfEmptyLocked(bucket);
                        releaseHandle = entry.Handle;
                    }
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
                existing = await TryRentInactiveAsync(
                    key,
                    parent,
                    maximumRetained,
                    activateOnRent,
                    cancellationToken);

                if (existing != null)
                {
                    return existing;
                }

                return await CreateRentedEntryAsync(
                    key,
                    parent,
                    maximumRetained,
                    activateOnRent,
                    cancellationToken);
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

        public async Task ReturnAsync(
            GameObject instance,
            CancellationToken cancellationToken = default)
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

                if (!_owners.TryGetValue(instance, out PoolEntry entry))
                {
                    throw new InvalidOperationException(
                        "The GameObject does not belong to this pool service.");
                }

                PoolBucket bucket = entry.Owner;

                if (bucket.InactiveLookup.Contains(instance))
                {
                    throw new InvalidOperationException(
                        "The GameObject has already been returned.");
                }

                if (instance == null)
                {
                    RemoveEntryLocked(entry);
                    RemoveBucketIfEmptyLocked(bucket);
                    releaseHandle = entry.Handle;
                }
                else
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    await _dispatcher.InvokeAsync(
                        () =>
                        {
                            instance.SetActive(false);
                            instance.transform.SetParent(_poolRoot, false);
                        },
                        CancellationToken.None);

                    if (bucket.Inactive.Count < bucket.MaximumRetained)
                    {
                        AddInactiveLocked(entry);
                    }
                    else
                    {
                        RemoveEntryLocked(entry);
                        RemoveBucketIfEmptyLocked(bucket);
                        releaseHandle = entry.Handle;
                    }
                }
            }
            finally
            {
                _stateGate.Release();
            }

            await ReleaseHandleAsync(releaseHandle);
        }

        public async Task ClearInactiveAsync(
            string key,
            CancellationToken cancellationToken = default)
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

        public Task ReleaseAllAsync(
            CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();
            return ReleaseAllCoreAsync(cancellationToken);
        }

        public Task ShutdownAsync(
            CancellationToken cancellationToken = default)
        {
            return ShutdownCoreAsync();
        }

        UniTask ISceneServiceLifetime.InitializeAsync(
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            ThrowIfUnavailable();
            return UniTask.CompletedTask;
        }

        UniTask ISceneServiceLifetime.ShutdownAsync(
            CancellationToken cancellationToken)
        {
            return ShutdownCoreAsync().AsUniTask();
        }

        public void Dispose()
        {
            if (Interlocked.CompareExchange(
                    ref _disposeState,
                    1,
                    0) != 0)
            {
                return;
            }

            Interlocked.Exchange(ref _shutdownState, 1);
            DetachLowMemory();

            bool creationEntered = _creationGate.Wait(0);
            if (!creationEntered)
            {
                Volatile.Write(ref _disposeState, 0);
                throw new InvalidOperationException(
                    "GameObject pool disposal requires completed async shutdown.");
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
                throw new AggregateException(
                    "GameObject pool disposal completed with errors.",
                    exceptions);
            }
        }

        private async Task CreateInactiveEntryAsync(
            string key,
            PoolBucket bucket,
            int targetInactiveCount,
            CancellationToken cancellationToken)
        {
            IUnityResourceInstanceHandle handle = null;
            bool committed = false;

            try
            {
                handle = await _resources.InstantiateHandleAsync(
                    key,
                    _poolRoot,
                    false,
                    cancellationToken);

                GameObject instance = handle.Instance;
                cancellationToken.ThrowIfCancellationRequested();

                await _dispatcher.InvokeAsync(
                    () =>
                    {
                        instance.transform.SetParent(_poolRoot, false);
                        instance.SetActive(false);
                    },
                    CancellationToken.None);

                await _stateGate.WaitAsync(CancellationToken.None);

                try
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    ThrowIfUnavailable();
                    EnsureCurrentBucketLocked(key, bucket);

                    if (bucket.Inactive.Count >= targetInactiveCount)
                    {
                        return;
                    }

                    PoolEntry entry = new PoolEntry(
                        instance,
                        handle,
                        bucket);
                    AddEntryLocked(entry);
                    AddInactiveLocked(entry);
                    committed = true;
                }
                finally
                {
                    _stateGate.Release();
                }
            }
            finally
            {
                if (!committed)
                {
                    await ReleaseHandleAsync(handle);
                }
            }
        }

        private async Task<GameObject> CreateRentedEntryAsync(
            string key,
            Transform parent,
            int maximumRetained,
            bool activateOnRent,
            CancellationToken cancellationToken)
        {
            IUnityResourceInstanceHandle handle = null;
            bool committed = false;

            try
            {
                handle = await _resources.InstantiateHandleAsync(
                    key,
                    activateOnRent ? parent : _poolRoot,
                    false,
                    cancellationToken);

                GameObject instance = handle.Instance;
                cancellationToken.ThrowIfCancellationRequested();

                await _dispatcher.InvokeAsync(
                    () =>
                    {
                        ConfigureRentedInstance(
                            instance,
                            parent,
                            activateOnRent);
                    },
                    CancellationToken.None);

                await _stateGate.WaitAsync(CancellationToken.None);

                try
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    ThrowIfUnavailable();

                    PoolBucket bucket = GetOrCreateBucketLocked(
                        key,
                        maximumRetained);

                    AddEntryLocked(
                        new PoolEntry(
                            instance,
                            handle,
                            bucket));
                    committed = true;
                }
                finally
                {
                    _stateGate.Release();
                }

                return instance;
            }
            finally
            {
                if (!committed)
                {
                    await ReleaseHandleAsync(handle);
                }
            }
        }

        private async Task<GameObject> TryRentInactiveAsync(
            string key,
            Transform parent,
            int maximumRetained,
            bool activateOnRent,
            CancellationToken cancellationToken)
        {
            await _stateGate.WaitAsync(cancellationToken);

            try
            {
                ThrowIfUnavailable();

                if (!_pools.TryGetValue(key, out PoolBucket bucket))
                {
                    return null;
                }

                EnsureMaximumRetainedLocked(bucket, maximumRetained);

                while (bucket.Inactive.Count > 0)
                {
                    GameObject instance = bucket.Inactive.Pop();
                    bucket.InactiveLookup.Remove(instance);

                    if (!_owners.TryGetValue(instance, out PoolEntry entry))
                    {
                        throw new InvalidOperationException(
                            $"Pool '{key}' lost ownership of an inactive instance.");
                    }

                    if (instance == null)
                    {
                        RemoveEntryLocked(entry);
                        await ReleaseHandleAsync(entry.Handle);
                        continue;
                    }

                    try
                    {
                        cancellationToken.ThrowIfCancellationRequested();

                        await _dispatcher.InvokeAsync(
                            () =>
                            {
                                ConfigureRentedInstance(
                                    instance,
                                    parent,
                                    activateOnRent);
                            },
                            CancellationToken.None);

                        cancellationToken.ThrowIfCancellationRequested();
                        ThrowIfUnavailable();
                        return instance;
                    }
                    catch (Exception rentException)
                    {
                        try
                        {
                            await RestoreInactiveEntryAsync(entry);
                        }
                        catch (Exception cleanupException)
                        {
                            throw new AggregateException(
                                "Renting and restoring a pooled instance both failed.",
                                rentException,
                                cleanupException);
                        }

                        throw;
                    }
                }

                RemoveBucketIfEmptyLocked(bucket);
                return null;
            }
            finally
            {
                _stateGate.Release();
            }
        }

        private async Task RestoreInactiveEntryAsync(PoolEntry entry)
        {
            if (entry.Instance == null)
            {
                RemoveEntryLocked(entry);
                RemoveBucketIfEmptyLocked(entry.Owner);
                await ReleaseHandleAsync(entry.Handle);
                return;
            }

            await _dispatcher.InvokeAsync(
                () =>
                {
                    entry.Instance.SetActive(false);
                    entry.Instance.transform.SetParent(_poolRoot, false);
                },
                CancellationToken.None);

            AddInactiveLocked(entry);
        }

        private void RestoreInactiveEntry(PoolEntry entry)
        {
            if (entry.Instance == null)
            {
                RemoveEntryLocked(entry);
                RemoveBucketIfEmptyLocked(entry.Owner);
                entry.Handle.Release();
                return;
            }

            ConfigureInactiveInstance(entry.Instance);
            AddInactiveLocked(entry);
        }

        private static void ConfigureRentedInstance(
            GameObject instance,
            Transform parent,
            bool activateOnRent)
        {
            if (!activateOnRent)
            {
                instance.SetActive(false);
            }

            instance.transform.SetParent(parent, false);

            if (activateOnRent)
            {
                instance.SetActive(true);
            }
        }

        private void ConfigureInactiveInstance(GameObject instance)
        {
            instance.SetActive(false);
            instance.transform.SetParent(_poolRoot, false);
        }

        private async Task ShutdownCoreAsync()
        {
            Interlocked.Exchange(ref _shutdownState, 1);
            DetachLowMemory();
            await ReleaseAllCoreAsync(CancellationToken.None);
        }

        private async Task ReleaseAllCoreAsync(
            CancellationToken cancellationToken)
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

        private PoolBucket GetOrCreateBucketLocked(
            string key,
            int maximumRetained)
        {
            if (_pools.TryGetValue(key, out PoolBucket bucket))
            {
                EnsureMaximumRetainedLocked(bucket, maximumRetained);
                return bucket;
            }

            bucket = new PoolBucket(key, maximumRetained);
            _pools.Add(key, bucket);
            UpdatePoolCountLocked();
            return bucket;
        }

        private static void EnsureMaximumRetainedLocked(
            PoolBucket bucket,
            int maximumRetained)
        {
            if (bucket.MaximumRetained != maximumRetained)
            {
                throw new InvalidOperationException(
                    $"Pool '{bucket.Key}' already uses maximum retained size " +
                    $"{bucket.MaximumRetained}.");
            }
        }

        private void EnsureCurrentBucketLocked(
            string key,
            PoolBucket expected)
        {
            if (!_pools.TryGetValue(key, out PoolBucket current) ||
                !ReferenceEquals(current, expected))
            {
                throw new InvalidOperationException(
                    $"Pool '{key}' changed while an instance was loading.");
            }
        }

        private void AddEntryLocked(PoolEntry entry)
        {
            if (!entry.Owner.All.Add(entry.Instance))
            {
                throw new InvalidOperationException(
                    $"Pool '{entry.Owner.Key}' already tracks the instance.");
            }

            try
            {
                _owners.Add(entry.Instance, entry);
            }
            catch
            {
                entry.Owner.All.Remove(entry.Instance);
                throw;
            }

            UpdateInstanceCountLocked();
        }

        private static void AddInactiveLocked(PoolEntry entry)
        {
            if (!entry.Owner.InactiveLookup.Add(entry.Instance))
            {
                throw new InvalidOperationException(
                    $"Pool '{entry.Owner.Key}' already marks the instance inactive.");
            }

            entry.Owner.Inactive.Push(entry.Instance);
        }

        private void RemoveEntryLocked(PoolEntry entry)
        {
            entry.Owner.InactiveLookup.Remove(entry.Instance);
            entry.Owner.All.Remove(entry.Instance);
            _owners.Remove(entry.Instance);
            UpdateInstanceCountLocked();
        }

        private async Task RemoveEmptyBucketAsync(string key)
        {
            await _stateGate.WaitAsync(CancellationToken.None);

            try
            {
                if (_pools.TryGetValue(key, out PoolBucket bucket))
                {
                    RemoveBucketIfEmptyLocked(bucket);
                }
            }
            finally
            {
                _stateGate.Release();
            }
        }

        private void RemoveBucketIfEmptyLocked(PoolBucket bucket)
        {
            if (bucket.All.Count != 0 ||
                !_pools.TryGetValue(bucket.Key, out PoolBucket current) ||
                !ReferenceEquals(current, bucket))
            {
                return;
            }

            _pools.Remove(bucket.Key);
            UpdatePoolCountLocked();
        }

        private PoolEntry[] RemoveInactiveEntriesLocked(PoolBucket bucket)
        {
            PoolEntry[] entries = new PoolEntry[bucket.Inactive.Count];
            int index = 0;

            while (bucket.Inactive.Count > 0)
            {
                GameObject instance = bucket.Inactive.Pop();
                bucket.InactiveLookup.Remove(instance);

                if (!_owners.TryGetValue(instance, out PoolEntry entry))
                {
                    throw new InvalidOperationException(
                        $"Pool '{bucket.Key}' lost ownership of an inactive instance.");
                }

                bucket.All.Remove(instance);
                _owners.Remove(instance);
                entries[index++] = entry;
            }

            UpdateInstanceCountLocked();
            return entries;
        }

        private PoolEntry[] RemoveAllEntriesLocked()
        {
            if (_owners.Count == 0)
            {
                _pools.Clear();
                UpdatePoolCountLocked();
                return Array.Empty<PoolEntry>();
            }

            PoolEntry[] entries = new PoolEntry[_owners.Count];
            _owners.Values.CopyTo(entries, 0);
            _owners.Clear();
            _pools.Clear();
            UpdateInstanceCountLocked();
            UpdatePoolCountLocked();
            return entries;
        }

        private static void ReleaseEntries(PoolEntry[] entries)
        {
            List<Exception> exceptions = null;

            for (int index = 0; index < entries.Length; index++)
            {
                try
                {
                    entries[index].Handle.Release();
                }
                catch (Exception exception)
                {
                    AddException(ref exceptions, exception);
                }
            }

            if (exceptions != null)
            {
                throw new AggregateException(
                    "One or more pooled instances failed during release.",
                    exceptions);
            }
        }

        private Task ReleaseEntriesAsync(PoolEntry[] entries)
        {
            if (entries.Length == 0)
            {
                return Task.CompletedTask;
            }

            if (_dispatcher.IsMainThread)
            {
                ReleaseEntries(entries);
                return Task.CompletedTask;
            }

            return _dispatcher.InvokeAsync(
                () => ReleaseEntries(entries),
                CancellationToken.None);
        }

        private Task ReleaseHandleAsync(IUnityResourceInstanceHandle handle)
        {
            if (handle == null)
            {
                return Task.CompletedTask;
            }

            if (_dispatcher.IsMainThread)
            {
                handle.Release();
                return Task.CompletedTask;
            }

            return _dispatcher.InvokeAsync(
                handle.Release,
                CancellationToken.None);
        }

        private void DestroyPoolRoot()
        {
            if (_dispatcher.IsMainThread)
            {
                DestroyPoolRootOnMainThread();
                return;
            }

            _dispatcher.Post(DestroyPoolRootOnMainThread);
        }

        private void DestroyPoolRootOnMainThread()
        {
            if (_poolRoot == null)
            {
                return;
            }

            if (UnityEngine.Application.isPlaying)
            {
                UnityEngine.Object.Destroy(_poolRoot.gameObject);
            }
            else
            {
                // Composition validation also creates this owned transient root in Edit Mode.
                UnityEngine.Object.DestroyImmediate(_poolRoot.gameObject);
            }
        }

        private void UpdatePoolCountLocked()
        {
            Volatile.Write(ref _poolCount, _pools.Count);
        }

        private void UpdateInstanceCountLocked()
        {
            Volatile.Write(ref _instanceCount, _owners.Count);
        }

        private void ThrowIfUnavailable()
        {
            ThrowIfDisposed();

            if (Volatile.Read(ref _shutdownState) != 0)
            {
                throw new InvalidOperationException(
                    "GameObject pool is shutting down.");
            }
        }

        private void ThrowIfDisposed()
        {
            if (Volatile.Read(ref _disposeState) != 0)
            {
                throw new ObjectDisposedException(
                    nameof(UnityGameObjectPoolService));
            }
        }

        private void RequireMainThread(string operation)
        {
            if (!_dispatcher.IsMainThread)
            {
                throw new InvalidOperationException(
                    $"{operation} must run on the Unity main thread.");
            }
        }

        private static string RequireKey(string key)
        {
            if (string.IsNullOrWhiteSpace(key))
            {
                throw new ArgumentException(
                    "Pool key cannot be empty.",
                    nameof(key));
            }

            return key.Trim();
        }

        private static void ValidateMaximumRetained(int maximumRetained)
        {
            if (maximumRetained <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(maximumRetained));
            }
        }

        private static void AddException(
            ref List<Exception> exceptions,
            Exception exception)
        {
            if (exceptions == null)
            {
                exceptions = new List<Exception>();
            }

            exceptions.Add(exception);
        }

        private sealed class PoolBucket
        {
            public string Key { get; }
            public int MaximumRetained { get; }
            public Stack<GameObject> Inactive { get; }
            public HashSet<GameObject> InactiveLookup { get; }
            public HashSet<GameObject> All { get; }

            public PoolBucket(string key, int maximumRetained)
            {
                Key = key;
                MaximumRetained = maximumRetained;
                Inactive = new Stack<GameObject>(maximumRetained);
                InactiveLookup = new HashSet<GameObject>(
                    maximumRetained,
                    GameObjectReferenceComparer.Instance);
                All = new HashSet<GameObject>(
                    maximumRetained,
                    GameObjectReferenceComparer.Instance);
            }
        }

        private readonly struct PoolEntry
        {
            public GameObject Instance { get; }
            public IUnityResourceInstanceHandle Handle { get; }
            public PoolBucket Owner { get; }

            public PoolEntry(
                GameObject instance,
                IUnityResourceInstanceHandle handle,
                PoolBucket owner)
            {
                Instance = instance
                    ?? throw new ArgumentNullException(nameof(instance));
                Handle = handle
                    ?? throw new ArgumentNullException(nameof(handle));
                Owner = owner
                    ?? throw new ArgumentNullException(nameof(owner));
            }
        }

        private sealed class GameObjectReferenceComparer :
            IEqualityComparer<GameObject>
        {
            public static readonly GameObjectReferenceComparer Instance =
                new GameObjectReferenceComparer();

            public bool Equals(GameObject left, GameObject right) =>
                ReferenceEquals(left, right);

            public int GetHashCode(GameObject value) =>
                RuntimeHelpers.GetHashCode(value);
        }
    }
}
