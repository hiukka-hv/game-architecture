using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.Network
{
    /// <summary>
    /// Performs one reachability check against a configured endpoint.
    /// </summary>
    public interface IConnectivityProbe
    {
        /// <summary>Runs the check; failures are reported in the result rather than thrown.</summary>
        Task<ConnectivityProbeResult> CheckAsync(CancellationToken cancellationToken = default);
    }
}
