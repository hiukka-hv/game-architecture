using System;

namespace UnityArchitect.Systems.Network
{
    public sealed class ConnectivityMonitorOptions
    {
        private static readonly TimeSpan DefaultOnlineCheckInterval =
            TimeSpan.FromSeconds(30d);
        private static readonly TimeSpan DefaultOfflineRetryInterval =
            TimeSpan.FromSeconds(3d);

        public static ConnectivityMonitorOptions Default { get; } =
            new ConnectivityMonitorOptions(
                DefaultOnlineCheckInterval,
                DefaultOfflineRetryInterval);

        public TimeSpan OnlineCheckInterval { get; }
        public TimeSpan OfflineRetryInterval { get; }

        public ConnectivityMonitorOptions(
            TimeSpan onlineCheckInterval,
            TimeSpan offlineRetryInterval)
        {
            if (onlineCheckInterval <= TimeSpan.Zero)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(onlineCheckInterval),
                    "Online check interval must be greater than zero.");
            }

            if (offlineRetryInterval <= TimeSpan.Zero)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(offlineRetryInterval),
                    "Offline retry interval must be greater than zero.");
            }

            OnlineCheckInterval = onlineCheckInterval;
            OfflineRetryInterval = offlineRetryInterval;
        }
    }
}
