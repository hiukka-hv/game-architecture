using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Pooling
{
    /// <summary>
    /// Pools addressable GameObjects by resource key. Each key has one pool whose retained size is fixed by
    /// the first caller; later callers must pass the same <c>maximumRetained</c>.
    /// </summary>
    public interface IUnityGameObjectPoolService
    {
        public const int DefaultMaximumRetained = 32;

        /// <summary>Gets the number of keys that currently own a pool.</summary>
        int PoolCount { get; }

        /// <summary>Gets the number of instances owned by all pools, rented or inactive.</summary>
        int InstanceCount { get; }

        /// <summary>Creates inactive instances until <c>count</c> are waiting in the pool for the key.</summary>
        Task PreloadAsync(
            string key,
            int count,
            int maximumRetained = DefaultMaximumRetained,
            CancellationToken cancellationToken = default);

        /// <summary>Rents an active instance, creating one when no inactive instance is available.</summary>
        Task<GameObject> RentAsync(
            string key,
            Transform parent = null,
            int maximumRetained = DefaultMaximumRetained,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Rents an owned instance without activating it so callers can
        /// configure state before OnEnable and rendering.
        /// </summary>
        Task<GameObject> RentInactiveAsync(
            string key,
            Transform parent = null,
            int maximumRetained = DefaultMaximumRetained,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Attempts a synchronous main-thread rent from already inactive
        /// capacity. This method never creates an instance or waits.
        /// </summary>
        bool TryRent(
            string key,
            out GameObject instance,
            Transform parent = null,
            int maximumRetained = DefaultMaximumRetained,
            bool activateOnRent = true);

        /// <summary>
        /// Attempts a synchronous main-thread return. A false result leaves
        /// ownership with the caller so the operation can be retried.
        /// </summary>
        bool TryReturn(GameObject instance);

        /// <summary>
        /// Returns an instance. It is released instead of retained when the pool already holds
        /// <c>maximumRetained</c> inactive instances.
        /// </summary>
        Task ReturnAsync(GameObject instance, CancellationToken cancellationToken = default);

        /// <summary>Releases the inactive instances of one key; rented instances stay with their callers.</summary>
        Task ClearInactiveAsync(string key, CancellationToken cancellationToken = default);

        /// <summary>Releases every owned instance, including rented ones, and drops all pools.</summary>
        Task ReleaseAllAsync(CancellationToken cancellationToken = default);
    }
}
