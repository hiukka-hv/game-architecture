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
        NetworkConnectionType ConnectionType { get; }

        bool IsReachable { get; }

        event Action<NetworkConnectionType> Changed;
    }
}
