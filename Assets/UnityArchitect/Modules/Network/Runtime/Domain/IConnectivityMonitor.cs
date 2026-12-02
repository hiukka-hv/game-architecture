using System;
using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.Network
{
    /// <summary>
    /// Tracks real reachability by probing an endpoint, because a network interface does not prove Internet access.
    /// </summary>
    public interface IConnectivityMonitor
    {
        /// <summary>Gets the latest snapshot; safe to read from any thread.</summary>
        ConnectivitySnapshot Current { get; }

        /// <summary>Raised when <see cref="Current"/> changes.</summary>
        event Action<ConnectivitySnapshot> Changed;

        /// <summary>Probes immediately and returns the resulting snapshot.</summary>
        Task<ConnectivitySnapshot> CheckNowAsync(CancellationToken cancellationToken = default);
    }
}
