using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.RemoteConfig
{
    /// <summary>
    /// Provider that fetches Remote Config values (for example Firebase). Implementations must honor cancellation.
    /// </summary>
    public interface IRemoteConfigSource
    {
        /// <summary>Fetches the current provider values.</summary>
        Task<RemoteConfigPayload> FetchAsync(CancellationToken cancellationToken = default);
    }
}
