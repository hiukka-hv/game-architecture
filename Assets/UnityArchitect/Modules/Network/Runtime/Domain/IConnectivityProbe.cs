using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.Network
{
    public enum ConnectivityProbeStatus
    {
        Online,
        InternetUnreachable,
        ServiceUnavailable,
        UnexpectedResponse,
        Failed
    }

    public readonly struct ConnectivityProbeResult
    {
        public ConnectivityProbeStatus Status { get; }
        public long ResponseCode { get; }
        public string Detail { get; }

        public bool IsOnline =>
            Status == ConnectivityProbeStatus.Online;

        public ConnectivityProbeResult(
            ConnectivityProbeStatus status,
            long responseCode = 0L,
            string detail = null)
        {
            Status = status;
            ResponseCode = responseCode;
            Detail = detail ?? string.Empty;
        }
    }

    public interface IConnectivityProbe
    {
        Task<ConnectivityProbeResult> CheckAsync(
            CancellationToken cancellationToken = default);
    }
}
