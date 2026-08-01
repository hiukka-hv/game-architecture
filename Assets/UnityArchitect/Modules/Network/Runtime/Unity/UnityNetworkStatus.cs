using System;
using UnityArchitect.Platforms.Unity.Lifecycle;
using UnityArchitect.Systems.Network;

namespace UnityArchitect.Platforms.Unity.Network
{
    internal sealed class UnityNetworkStatus : INetworkStatus, IDisposable
    {
        private const float PollInterval = 0.5f;
        private readonly IUnityLifecycle _lifecycle;
        private double _nextPoll;
        private bool _disposed;

        public NetworkConnectionType ConnectionType { get; private set; }
        public bool IsReachable =>
            ConnectionType == NetworkConnectionType.Carrier ||
            ConnectionType == NetworkConnectionType.LocalAreaNetwork;

        public event Action<NetworkConnectionType> Changed;

        public UnityNetworkStatus(IUnityLifecycle lifecycle)
        {
            _lifecycle = lifecycle
                ?? throw new ArgumentNullException(nameof(lifecycle));
            ConnectionType = ReadConnectionType();
            _lifecycle.Updated += Poll;
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _lifecycle.Updated -= Poll;
            Changed = null;
        }

        private void Poll()
        {
            double now = UnityEngine.Time.unscaledTimeAsDouble;
            if (_disposed || now < _nextPoll)
            {
                return;
            }

            _nextPoll = now + PollInterval;
            NetworkConnectionType current = ReadConnectionType();

            if (current == ConnectionType)
            {
                return;
            }

            ConnectionType = current;
            Changed?.Invoke(current);
        }

        private static NetworkConnectionType ReadConnectionType()
        {
            switch (UnityEngine.Application.internetReachability)
            {
                case UnityEngine.NetworkReachability.NotReachable:
                    return NetworkConnectionType.Unavailable;
                case UnityEngine.NetworkReachability.ReachableViaCarrierDataNetwork:
                    return NetworkConnectionType.Carrier;
                case UnityEngine.NetworkReachability.ReachableViaLocalAreaNetwork:
                    return NetworkConnectionType.LocalAreaNetwork;
                default:
                    return NetworkConnectionType.Unknown;
            }
        }
    }
}
