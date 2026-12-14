using System;
using UnityArchitect.Platforms.Unity.Lifecycle;
using UnityArchitect.Systems.Network;
using UnityArchitect.Systems.Threading;

namespace UnityArchitect.Platforms.Unity.Network
{
    internal sealed partial class UnityConnectivityMonitor
    {
        private void HandleUpdated()
        {
            if (_disposed ||
                _lifecycle.IsPaused ||
                _lifecycle.IsQuitting ||
                _activeProbe != null ||
                UnityEngine.Time.unscaledTimeAsDouble < _nextCheck)
            {
                return;
            }

            if (!_networkStatus.HasNetworkInterface)
            {
                Publish(new ConnectivitySnapshot( ConnectivityState.NoInterface, _networkStatus.ConnectionType));
                ScheduleNext(isOnline: false);
                return;
            }

            _ = StartProbeOnMainThread(showChecking: false);
        }

        private void HandleNetworkChanged(NetworkConnectionType connectionType)
        {
            if (_disposed)
            {
                return;
            }

            _failedProbes = 0;

            if (!_networkStatus.HasNetworkInterface)
            {
                Publish(new ConnectivitySnapshot( ConnectivityState.NoInterface, connectionType));
                CancelActiveProbe(Current);
                ScheduleNext(isOnline: false);
                return;
            }

            _ = StartProbeOnMainThread(showChecking: true);
        }

        private void HandleFocusChanged(bool hasFocus)
        {
            if (hasFocus)
            {
                CheckAfterResume();
            }
        }

        private void HandlePauseChanged(bool paused)
        {
            if (!paused)
            {
                CheckAfterResume();
            }
        }

        private void CheckAfterResume()
        {
            if (_disposed)
            {
                return;
            }

            _failedProbes = 0;

            if (!_networkStatus.HasNetworkInterface)
            {
                Publish(new ConnectivitySnapshot( ConnectivityState.NoInterface, _networkStatus.ConnectionType));
                CancelActiveProbe(Current);
                ScheduleNext(isOnline: false);
                return;
            }

            ConnectivityState state = Current.State;
            bool showChecking =
                state == ConnectivityState.Unknown ||
                state == ConnectivityState.NoInterface;
            _ = StartProbeOnMainThread(showChecking);
        }

        private void ScheduleAfterProbe(bool isOnline)
        {
            if (isOnline)
            {
                _failedProbes = 0;
                ScheduleNext(isOnline: true);
                return;
            }

            _failedProbes = Math.Min(_failedProbes + 1, 16);
            _nextCheck =
                UnityEngine.Time.unscaledTimeAsDouble +
                GetOfflineRetryDelaySeconds(_offlineRetryIntervalSeconds, _failedProbes);
        }

        internal static double GetOfflineRetryDelaySeconds(double baseSeconds, int failedProbes)
        {
            if (failedProbes <= 1 || baseSeconds >= MaximumOfflineRetrySeconds)
            {
                return baseSeconds;
            }

            double delay = baseSeconds * Math.Pow(2d, failedProbes - 1);
            return Math.Min(delay, MaximumOfflineRetrySeconds);
        }

        private void ScheduleNext(bool isOnline)
        {
            _nextCheck =
                UnityEngine.Time.unscaledTimeAsDouble +
                (isOnline
                    ? _onlineCheckIntervalSeconds
                    : _offlineRetryIntervalSeconds);
        }
    }
}
