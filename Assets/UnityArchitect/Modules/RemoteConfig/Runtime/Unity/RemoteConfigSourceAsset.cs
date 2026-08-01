using UnityEngine;
using UnityArchitect.Systems.RemoteConfig;

namespace UnityArchitect.Platforms.Unity.RemoteConfig
{
    public abstract class RemoteConfigSourceAsset :
        ScriptableObject,
        IRemoteConfigSource
    {
        public virtual void Validate()
        {
        }

        public abstract System.Threading.Tasks.Task<
            RemoteConfigPayload> FetchAsync(
                System.Threading.CancellationToken
                    cancellationToken = default);
    }
}
