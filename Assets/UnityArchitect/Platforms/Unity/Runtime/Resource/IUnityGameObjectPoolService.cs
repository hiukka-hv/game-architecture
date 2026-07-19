using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Resource
{
    public interface IUnityGameObjectPoolService
    {
        int PoolCount { get; }

        int InstanceCount { get; }

        Task PreloadAsync(
            string key,
            int count,
            int maximumRetained = 32,
            CancellationToken cancellationToken = default);

        Task<GameObject> RentAsync(
            string key,
            Transform parent = null,
            int maximumRetained = 32,
            CancellationToken cancellationToken = default);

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
