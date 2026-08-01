using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Resource
{
    public interface IUnityResourceService
    {
        Task<GameObject> InstantiateAsync(
            string key,
            Transform parent = null,
            bool instantiateInWorldSpace = false,
            CancellationToken cancellationToken = default);

        void ReleaseInstance(
            GameObject instance);
    }
}