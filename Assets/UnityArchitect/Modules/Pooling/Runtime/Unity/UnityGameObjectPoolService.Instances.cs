using System;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityArchitect.Core.Application;
using UnityArchitect.Platforms.Unity.Lifecycle;
using UnityArchitect.Platforms.Unity.Resource;
using UnityArchitect.Platforms.Unity.Scene;
using UnityArchitect.Systems.Threading;

namespace UnityArchitect.Platforms.Unity.Pooling
{
    internal sealed partial class UnityGameObjectPoolService
    {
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
                handle = await _resources.InstantiateHandleAsync(key, _poolRoot, false, cancellationToken);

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

                    PoolEntry entry = new PoolEntry(instance, handle, bucket);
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
                        ConfigureRentedInstance(instance, parent, activateOnRent);
                    },
                    CancellationToken.None);

                await _stateGate.WaitAsync(CancellationToken.None);

                try
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    ThrowIfUnavailable();

                    PoolBucket bucket = GetOrCreateBucketLocked(key, maximumRetained);

                    AddEntryLocked(new PoolEntry( instance, handle, bucket));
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
                                ConfigureRentedInstance(instance, parent, activateOnRent);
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
                DetachEntryLocked(entry);
                await ReleaseHandleAsync(entry.Handle);
                return;
            }

            await _dispatcher.InvokeAsync(() => ConfigureInactiveInstance(entry.Instance), CancellationToken.None);

            AddInactiveLocked(entry);
        }

        private void RestoreInactiveEntry(PoolEntry entry)
        {
            if (entry.Instance == null)
            {
                DetachEntryLocked(entry);
                entry.Handle.Release();
                return;
            }

            ConfigureInactiveInstance(entry.Instance);
            AddInactiveLocked(entry);
        }

        private static void ConfigureRentedInstance(GameObject instance, Transform parent, bool activateOnRent)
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
    }
}
