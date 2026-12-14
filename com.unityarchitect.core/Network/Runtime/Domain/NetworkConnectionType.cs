
namespace UnityArchitect.Systems.Network
{
    /// <summary>The local network route reported by the platform.</summary>
    public enum NetworkConnectionType
    {
        /// <summary>The platform has not reported a route.</summary>
        Unknown,

        /// <summary>No route is available.</summary>
        Unavailable,

        /// <summary>Mobile data.</summary>
        Carrier,

        /// <summary>Wi-Fi or wired network.</summary>
        LocalAreaNetwork
    }
}
