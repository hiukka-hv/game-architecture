using System;

namespace UnityArchitect.Systems.Network
{
    /// <summary>
    /// Reports the platform's local network interface status.
    /// </summary>
    public interface INetworkStatus
    {
        /// <summary>
        /// Gets the local network route reported by the platform.
        /// </summary>
        NetworkConnectionType ConnectionType { get; }

        /// <summary>
        /// Gets whether the platform reports a usable network interface.
        /// This does not prove that the Internet or a backend is reachable.
        /// </summary>
        bool HasNetworkInterface { get; }

        /// <summary>Raised when <see cref="ConnectionType"/> changes.</summary>
        event Action<NetworkConnectionType> Changed;
    }
}
