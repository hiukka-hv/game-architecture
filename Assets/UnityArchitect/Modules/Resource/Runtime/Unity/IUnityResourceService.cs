using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Resource
{
    public interface IUnityResourceService
    {
        Task<IUnityResourceInstanceHandle> InstantiateHandleAsync(
            string key,
            Transform parent = null,
            bool instantiateInWorldSpace = false,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Legacy compatibility API. New code should prefer
        /// <see cref="InstantiateHandleAsync"/> so ownership cannot be lost.
        /// </summary>
        Task<GameObject> InstantiateAsync(
            string key,
            Transform parent = null,
            bool instantiateInWorldSpace = false,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Releases an instance returned by the legacy instantiate API.
        /// </summary>
        void ReleaseInstance(
            GameObject instance);
    }
}
