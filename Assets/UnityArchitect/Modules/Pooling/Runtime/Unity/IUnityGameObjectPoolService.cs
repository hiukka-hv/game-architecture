using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Pooling
{
    public interface IUnityGameObjectPoolService
    {
        public const int DefaultMaximumRetained = 32;

        int PoolCount { get; }

        int InstanceCount { get; }

        Task PreloadAsync(
            string key,
            int count,
            int maximumRetained = DefaultMaximumRetained,
            CancellationToken cancellationToken = default);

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

        Task ReturnAsync(
            GameObject instance,
            CancellationToken cancellationToken = default);

        Task ClearInactiveAsync(
            string key,
            CancellationToken cancellationToken = default);

        Task ReleaseAllAsync(
            CancellationToken cancellationToken = default);
    }
}
