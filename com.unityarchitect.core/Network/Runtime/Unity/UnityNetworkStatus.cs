using System;
using UnityArchitect.Core.Async;
using UnityArchitect.Platforms.Unity.Lifecycle;
using UnityArchitect.Systems.Network;

namespace UnityArchitect.Platforms.Unity.Network
{
    internal sealed class UnityNetworkStatus : INetworkStatus, IDisposable
    {
        private readonly IUnityLifecycle _lifecycle;
        private readonly double _pollIntervalSeconds;
        private double _nextPoll;
        private bool _disposed;

        public NetworkConnectionType ConnectionType { get; private set; }
        public bool HasNetworkInterface =>
            ConnectionType == NetworkConnectionType.Carrier ||
            ConnectionType == NetworkConnectionType.LocalAreaNetwork;

        public event Action<NetworkConnectionType> Changed;

        public UnityNetworkStatus(IUnityLifecycle lifecycle, UnityNetworkStatusOptions options)
        {
            _lifecycle = lifecycle
                ?? throw new ArgumentNullException(nameof(lifecycle));
            _pollIntervalSeconds =
                options.GetPollIntervalSeconds();
            ConnectionType = ReadConnectionType();
            _nextPoll =
                UnityEngine.Time.unscaledTimeAsDouble +
                _pollIntervalSeconds;
            _lifecycle.Updated += Poll;
            _lifecycle.FocusChanged += HandleFocusChanged;
            _lifecycle.PauseChanged += HandlePauseChanged;
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _lifecycle.Updated -= Poll;
            _lifecycle.FocusChanged -= HandleFocusChanged;
            _lifecycle.PauseChanged -= HandlePauseChanged;
            Changed = null;
        }

        private void Poll()
        {
            double now = UnityEngine.Time.unscaledTimeAsDouble;
            if (_disposed || now < _nextPoll)
            {
                return;
            }

            _nextPoll = now + _pollIntervalSeconds;
            Refresh();
        }

        private void HandleFocusChanged(bool hasFocus)
        {
            if (hasFocus)
            {
                RefreshAfterResume();
            }
        }

        private void HandlePauseChanged(bool paused)
        {
            if (!paused)
            {
                RefreshAfterResume();
            }
        }

        private void RefreshAfterResume()
        {
            if (_disposed)
            {
                return;
            }

            _nextPoll =
                UnityEngine.Time.unscaledTimeAsDouble +
                _pollIntervalSeconds;
            Refresh();
        }

        private void Refresh()
        {
            NetworkConnectionType current =
                ReadConnectionType();

            if (current == ConnectionType)
            {
                return;
            }

            ConnectionType = current;
            SafeEventInvoker.InvokeSafely(Changed, current, null, UnityEngine.Debug.LogException);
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
