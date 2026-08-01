using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityArchitect.Core.Application;
using UnityArchitect.Platforms.Unity.Scene;
using UnityArchitect.Systems.Threading;

namespace UnityArchitect.Platforms.Unity.Resource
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
        private readonly SemaphoreSlim _gate = new SemaphoreSlim(1, 1);
        private readonly Dictionary<string, PoolBucket> _pools =
            new Dictionary<string, PoolBucket>(StringComparer.Ordinal);
        private readonly Dictionary<GameObject, PoolBucket> _owners =
            new Dictionary<GameObject, PoolBucket>(GameObjectReferenceComparer.Instance);

        private bool _disposed;

        public int PoolCount => _pools.Count;
        public int InstanceCount => _owners.Count;

        public UnityGameObjectPoolService(
            IUnityResourceService resources,
            IMainThreadDispatcher dispatcher,
            Transform applicationRoot)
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
        }

        public async Task PreloadAsync(
            string key,
            int count,
            int maximumRetained = 32,
            CancellationToken cancellationToken = default)
        {
            key = RequireKey(key);

            if (count < 0 || count > maximumRetained)
            {
                throw new ArgumentOutOfRangeException(nameof(count));
            }

            await _gate.WaitAsync(cancellationToken);

            try
            {
                ThrowIfDisposed();
                PoolBucket bucket = GetOrCreateBucket(key, maximumRetained);

                while (bucket.Inactive.Count < count)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    GameObject instance = null;
                    bool committed = false;

                    try
                    {
                        instance = await _resources.InstantiateAsync(
                            key,
                            _poolRoot,
                            false,
                            cancellationToken);

                        cancellationToken.ThrowIfCancellationRequested();

                        await _dispatcher.InvokeAsync(
                            () => instance.SetActive(false),
                            CancellationToken.None);

                        if (!bucket.All.Add(instance))
                        {
                            throw new InvalidOperationException(
                                $"Pool '{key}' already tracks the preloaded instance.");
                        }

                        _owners.Add(instance, bucket);
                        bucket.Inactive.Push(instance);
                        committed = true;
                    }
                    finally
                    {
                        if (!committed && instance != null)
                        {
                            bucket.All.Remove(instance);
                            _owners.Remove(instance);
                            _resources.ReleaseInstance(instance);
                        }
                    }
                }
            }
            finally
            {
                _gate.Release();
            }
        }

        public async Task<GameObject> RentAsync(
            string key,
            Transform parent = null,
            int maximumRetained = 32,
            CancellationToken cancellationToken = default)
        {
            key = RequireKey(key);
            await _gate.WaitAsync(cancellationToken);

            try
            {
                ThrowIfDisposed();
                PoolBucket bucket = GetOrCreateBucket(key, maximumRetained);
                GameObject instance;
                bool rentedFromInactive;

                if (bucket.Inactive.Count > 0)
                {
                    instance = bucket.Inactive.Pop();
                    rentedFromInactive = true;
                }
                else
                {
                    instance = await _resources.InstantiateAsync(
                        key,
                        parent,
                        false,
                        cancellationToken);
                    rentedFromInactive = false;
                }

                try
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    await _dispatcher.InvokeAsync(
                        () =>
                        {
                            instance.transform.SetParent(parent, false);
                            instance.SetActive(true);
                        },
                        CancellationToken.None);

                    if (!rentedFromInactive)
                    {
                        if (!bucket.All.Add(instance))
                        {
                            throw new InvalidOperationException(
                                $"Pool '{key}' already tracks the rented instance.");
                        }

                        _owners.Add(instance, bucket);
                    }

                    return instance;
                }
                catch
                {
                    if (rentedFromInactive)
                    {
                        await _dispatcher.InvokeAsync(
                            () =>
                            {
                                instance.SetActive(false);
                                instance.transform.SetParent(
                                    _poolRoot,
                                    false);
                            },
                            CancellationToken.None);

                        bucket.Inactive.Push(instance);
                    }
                    else
                    {
                        bucket.All.Remove(instance);
                        _owners.Remove(instance);
                        _resources.ReleaseInstance(instance);
                    }

                    throw;
                }
            }
            finally
            {
                _gate.Release();
            }
        }

        public async Task ReturnAsync(
            GameObject instance,
            CancellationToken cancellationToken = default)
        {
            if (instance == null)
            {
                throw new ArgumentNullException(nameof(instance));
            }

            await _gate.WaitAsync(cancellationToken);

            try
            {
                ThrowIfDisposed();

                if (!_owners.TryGetValue(instance, out PoolBucket bucket))
                {
                    throw new InvalidOperationException(
                        $"GameObject '{instance.name}' does not belong to this pool service.");
                }

                if (bucket.Inactive.Contains(instance))
                {
                    throw new InvalidOperationException(
                        $"GameObject '{instance.name}' has already been returned.");
                }

                await _dispatcher.InvokeAsync(
                    () =>
                    {
                        instance.SetActive(false);
                        instance.transform.SetParent(_poolRoot, false);
                    },
                    cancellationToken);

                if (bucket.Inactive.Count < bucket.MaximumRetained)
                {
                    bucket.Inactive.Push(instance);
                }
                else
                {
                    bucket.All.Remove(instance);
                    _owners.Remove(instance);
                    _resources.ReleaseInstance(instance);
                }
            }
            finally
            {
                _gate.Release();
            }
        }

        public async Task ClearInactiveAsync(
            string key,
            CancellationToken cancellationToken = default)
        {
            key = RequireKey(key);
            await _gate.WaitAsync(cancellationToken);

            try
            {
                ThrowIfDisposed();

                if (!_pools.TryGetValue(key, out PoolBucket bucket))
                {
                    return;
                }

                while (bucket.Inactive.Count > 0)
                {
                    GameObject instance = bucket.Inactive.Pop();
                    bucket.All.Remove(instance);
                    _owners.Remove(instance);
                    _resources.ReleaseInstance(instance);
                }

                if (bucket.All.Count == 0)
                {
                    _pools.Remove(key);
                }
            }
            finally
            {
                _gate.Release();
            }
        }

        public async Task ReleaseAllAsync(
            CancellationToken cancellationToken = default)
        {
            await _gate.WaitAsync(cancellationToken);

            try
            {
                if (_disposed && _owners.Count == 0)
                {
                    return;
                }

                GameObject[] instances = new GameObject[_owners.Count];
                _owners.Keys.CopyTo(instances, 0);
                _owners.Clear();
                _pools.Clear();

                for (int index = 0; index < instances.Length; index++)
                {
                    if (instances[index] != null)
                    {
                        _resources.ReleaseInstance(instances[index]);
                    }
                }
            }
            finally
            {
                _gate.Release();
            }
        }

        public Task ShutdownAsync(
            CancellationToken cancellationToken = default)
        {
            return ReleaseAllAsync(cancellationToken);
        }

        UniTask ISceneServiceLifetime.InitializeAsync(
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return UniTask.CompletedTask;
        }

        UniTask ISceneServiceLifetime.ShutdownAsync(
            CancellationToken cancellationToken)
        {
            return ReleaseAllAsync(cancellationToken).AsUniTask();
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;

            if (_poolRoot == null)
            {
                return;
            }

            if (_dispatcher.IsMainThread)
            {
                UnityEngine.Object.Destroy(_poolRoot.gameObject);
            }
            else
            {
                _dispatcher.Post(
                    () =>
                    {
                        if (_poolRoot != null)
                        {
                            UnityEngine.Object.Destroy(_poolRoot.gameObject);
                        }
                    });
            }
        }

        private PoolBucket GetOrCreateBucket(
            string key,
            int maximumRetained)
        {
            if (maximumRetained <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(maximumRetained));
            }

            if (_pools.TryGetValue(key, out PoolBucket bucket))
            {
                if (bucket.MaximumRetained != maximumRetained)
                {
                    throw new InvalidOperationException(
                        $"Pool '{key}' already uses maximum retained size {bucket.MaximumRetained}.");
                }

                return bucket;
            }

            bucket = new PoolBucket(key, maximumRetained);
            _pools.Add(key, bucket);
            return bucket;
        }

        private void ThrowIfDisposed()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(UnityGameObjectPoolService));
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

        private sealed class PoolBucket
        {
            public string Key { get; }
            public int MaximumRetained { get; }
            public Stack<GameObject> Inactive { get; } = new Stack<GameObject>();
            public HashSet<GameObject> All { get; } =
                new HashSet<GameObject>(GameObjectReferenceComparer.Instance);

            public PoolBucket(string key, int maximumRetained)
            {
                Key = key;
                MaximumRetained = maximumRetained;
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
