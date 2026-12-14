
namespace UnityArchitect.Systems.Network
{
    /// <summary>
    /// Outcome of one probe attempt: the classification, the HTTP status code when there is one, and a short detail.
    /// </summary>
    public readonly struct ConnectivityProbeResult
    {
        public ConnectivityProbeStatus Status { get; }
        public long ResponseCode { get; }
        public string Detail { get; }

        public bool IsOnline =>
            Status == ConnectivityProbeStatus.Online;

        public ConnectivityProbeResult(ConnectivityProbeStatus status, long responseCode = 0L, string detail = null)
        {
            Status = status;
            ResponseCode = responseCode;
            Detail = detail ?? string.Empty;
        }
    }
}
