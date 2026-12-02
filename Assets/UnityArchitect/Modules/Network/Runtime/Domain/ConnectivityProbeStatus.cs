
namespace UnityArchitect.Systems.Network
{
    /// <summary>Classification of one probe attempt.</summary>
    public enum ConnectivityProbeStatus
    {
        Online,
        InternetUnreachable,
        ServiceUnavailable,
        UnexpectedResponse,
        Failed
    }
}
