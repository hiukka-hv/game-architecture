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
        private PoolBucket GetOrCreateBucketLocked(string key, int maximumRetained)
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

        private static void EnsureMaximumRetainedLocked(PoolBucket bucket, int maximumRetained)
        {
            if (bucket.MaximumRetained != maximumRetained)
            {
                throw new InvalidOperationException(
                    $"Pool '{bucket.Key}' already uses maximum retained size " +
                    $"{bucket.MaximumRetained}.");
            }
        }

        private void EnsureCurrentBucketLocked(string key, PoolBucket expected)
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

        // Resolves the owned entry for a return and rejects foreign or already-returned instances.
        private PoolEntry GetReturnableEntryLocked(GameObject instance)
        {
            if (!_owners.TryGetValue(instance, out PoolEntry entry))
            {
                throw new InvalidOperationException("The GameObject does not belong to this pool service.");
            }

            if (entry.Owner.InactiveLookup.Contains(instance))
            {
                throw new InvalidOperationException("The GameObject has already been returned.");
            }

            return entry;
        }

        // Keeps the entry inactive while the bucket has room. Otherwise it stops tracking the
        // entry and returns the handle the caller must release.
        private IUnityResourceInstanceHandle RetainOrDetachLocked(PoolEntry entry)
        {
            PoolBucket bucket = entry.Owner;

            if (bucket.Inactive.Count < bucket.MaximumRetained)
            {
                AddInactiveLocked(entry);
                return null;
            }

            DetachEntryLocked(entry);
            return entry.Handle;
        }

        // Stops tracking the entry and drops its bucket when it was the last instance.
        private void DetachEntryLocked(PoolEntry entry)
        {
            RemoveEntryLocked(entry);
            RemoveBucketIfEmptyLocked(entry.Owner);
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

        private void UpdatePoolCountLocked()
        {
            Volatile.Write(ref _poolCount, _pools.Count);
        }

        private void UpdateInstanceCountLocked()
        {
            Volatile.Write(ref _instanceCount, _owners.Count);
        }
    }
}
