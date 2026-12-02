using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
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
                InactiveLookup = new HashSet<GameObject>(maximumRetained, GameObjectReferenceComparer.Instance);
                All = new HashSet<GameObject>(maximumRetained, GameObjectReferenceComparer.Instance);
            }
        }

        private readonly struct PoolEntry
        {
            public GameObject Instance { get; }
            public IUnityResourceInstanceHandle Handle { get; }
            public PoolBucket Owner { get; }

            public PoolEntry(GameObject instance, IUnityResourceInstanceHandle handle, PoolBucket owner)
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
