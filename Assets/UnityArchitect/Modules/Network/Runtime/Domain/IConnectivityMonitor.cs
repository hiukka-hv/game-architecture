using System;
using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.Network
{
    public enum ConnectivityState
    {
        Unknown,
        Checking,
        NoInterface,
        Online,
        InternetUnreachable,
        ServiceUnavailable,
        UnexpectedResponse,
        ProbeFailed
    }

    public readonly struct ConnectivitySnapshot :
        IEquatable<ConnectivitySnapshot>
    {
        public ConnectivityState State { get; }
        public NetworkConnectionType ConnectionType { get; }
        public long ResponseCode { get; }
        public string Detail { get; }

        public bool IsOnline =>
            State == ConnectivityState.Online;

        public ConnectivitySnapshot(
            ConnectivityState state,
            NetworkConnectionType connectionType,
            long responseCode = 0L,
            string detail = null)
        {
            State = state;
            ConnectionType = connectionType;
            ResponseCode = responseCode;
            Detail = detail ?? string.Empty;
        }

        public bool Equals(ConnectivitySnapshot other)
        {
            return State == other.State &&
                ConnectionType == other.ConnectionType &&
                ResponseCode == other.ResponseCode &&
                string.Equals(
                    Detail,
                    other.Detail,
                    StringComparison.Ordinal);
        }

        public override bool Equals(object obj)
        {
            return obj is ConnectivitySnapshot other &&
                Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                int hashCode = (int)State;
                hashCode = (hashCode * 397) ^
                    (int)ConnectionType;
                hashCode = (hashCode * 397) ^
                    ResponseCode.GetHashCode();
                hashCode = (hashCode * 397) ^
                    StringComparer.Ordinal.GetHashCode(Detail);
                return hashCode;
            }
        }

        public static bool operator ==(
            ConnectivitySnapshot left,
            ConnectivitySnapshot right)
        {
            return left.Equals(right);
        }

        public static bool operator !=(
            ConnectivitySnapshot left,
            ConnectivitySnapshot right)
        {
            return !left.Equals(right);
        }
    }

    public interface IConnectivityMonitor
    {
        ConnectivitySnapshot Current { get; }

        event Action<ConnectivitySnapshot> Changed;

        Task<ConnectivitySnapshot> CheckNowAsync(
            CancellationToken cancellationToken = default);
    }
}
