using System;

namespace UnityArchitect.Systems.Network
{
    public enum NetworkConnectionType
    {
        Unknown,
        Unavailable,
        Carrier,
        LocalAreaNetwork
    }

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

        event Action<NetworkConnectionType> Changed;
    }
}
