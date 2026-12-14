using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Resource
{
    /// <summary>
    /// Instantiates Addressables prefabs on the main thread.
    /// </summary>
    public interface IUnityResourceService
    {
        /// <summary>
        /// Instantiates a prefab and returns a handle that owns the instance. Releasing the handle
        /// destroys the instance.
        /// </summary>
        Task<IUnityResourceInstanceHandle> InstantiateHandleAsync(
            string key,
            Transform parent = null,
            bool instantiateInWorldSpace = false,
            CancellationToken cancellationToken = default);
    }
}
