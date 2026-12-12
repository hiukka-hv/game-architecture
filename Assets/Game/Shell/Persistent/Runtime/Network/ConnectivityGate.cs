using System;
using System.Threading;
using System.Threading.Tasks;
using UnityArchitect.Systems.Network;

namespace Game.Persistent.Network
{
    internal sealed class ConnectivityGate : IConnectivityGate, IDisposable
    {
        private readonly INetworkStatus _networkStatus;
        private readonly IConnectivityMonitor _connectivityMonitor;
        private ConnectivitySnapshot _fallbackSnapshot;
        private bool _disposed;

        public ConnectivitySnapshot Current =>
            _connectivityMonitor?.Current ??
            _fallbackSnapshot;

        public event Action<ConnectivitySnapshot> Changed;

        public ConnectivityGate(
            INetworkStatus networkStatus,
            IConnectivityMonitor connectivityMonitor = null)
        {
            _networkStatus = networkStatus
                ?? throw new ArgumentNullException(nameof(networkStatus));
            _connectivityMonitor = connectivityMonitor;
            _fallbackSnapshot = CreateInterfaceSnapshot(
                _networkStatus.ConnectionType);

            if (_connectivityMonitor != null)
            {
                _connectivityMonitor.Changed += OnConnectivityChanged;
            }
            else
            {
                _networkStatus.Changed += OnNetworkStatusChanged;
            }
        }

        public IConnectivityGate.AccessResult Evaluate(
            ConnectivityAccessPolicy policy,
            ConnectivitySnapshot snapshot)
        {
            ThrowIfDisposed();
            ValidatePolicy(policy);

            bool available = policy.Validation ==
                ConnectivityAccessPolicy.ValidationMode.LocalInterface
                    ? HasNetworkInterface(snapshot.ConnectionType)
                    : snapshot.IsOnline;

            if (policy.Access == ConnectivityAccessPolicy.AccessMode.OfflineCapable ||
                available)
            {
                return new IConnectivityGate.AccessResult(
                    IConnectivityGate.AccessDecision.Allowed,
                    snapshot);
            }

            IConnectivityGate.AccessDecision decision =
                policy.Access == ConnectivityAccessPolicy.AccessMode.OnlineRequired
                    ? IConnectivityGate.AccessDecision.Blocked
                    : IConnectivityGate.AccessDecision.Degraded;

            string detail = string.IsNullOrWhiteSpace(snapshot.Detail)
                ? BuildUnavailableDetail(policy, snapshot)
                : snapshot.Detail;

            return new IConnectivityGate.AccessResult(decision, snapshot, detail);
        }

        public async Task<IConnectivityGate.AccessResult> EvaluateAsync(
            ConnectivityAccessPolicy policy,
            CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();
            ValidatePolicy(policy);
            cancellationToken.ThrowIfCancellationRequested();

            if (policy.Access == ConnectivityAccessPolicy.AccessMode.OfflineCapable ||
                policy.Validation == ConnectivityAccessPolicy.ValidationMode.LocalInterface)
            {
                return Evaluate(policy, Current);
            }

            if (_connectivityMonitor == null)
            {
                ConnectivitySnapshot unavailable = new ConnectivitySnapshot(
                    ConnectivityState.ProbeFailed,
                    _networkStatus.ConnectionType,
                    detail: "Active connectivity probe is not configured.");
                PublishFallback(unavailable);
                return Evaluate(policy, unavailable);
            }

            ConnectivitySnapshot snapshot = await _connectivityMonitor
                .CheckNowAsync(cancellationToken)
                .ConfigureAwait(false);
            return Evaluate(policy, snapshot);
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            if (_connectivityMonitor != null)
            {
                _connectivityMonitor.Changed -= OnConnectivityChanged;
            }
            else
            {
                _networkStatus.Changed -= OnNetworkStatusChanged;
            }

            Changed = null;
        }

        private void OnConnectivityChanged(ConnectivitySnapshot snapshot)
        {
            Changed?.Invoke(snapshot);
        }

        private void OnNetworkStatusChanged(NetworkConnectionType connectionType)
        {
            PublishFallback(CreateInterfaceSnapshot(connectionType));
        }

        private void PublishFallback(ConnectivitySnapshot snapshot)
        {
            if (_fallbackSnapshot == snapshot)
            {
                return;
            }

            _fallbackSnapshot = snapshot;
            Changed?.Invoke(snapshot);
        }

        private static ConnectivitySnapshot CreateInterfaceSnapshot(
            NetworkConnectionType connectionType)
        {
            ConnectivityState state = HasNetworkInterface(connectionType)
                ? ConnectivityState.Online
                : connectionType == NetworkConnectionType.Unavailable
                    ? ConnectivityState.NoInterface
                    : ConnectivityState.Unknown;
            return new ConnectivitySnapshot(state, connectionType);
        }

        private static bool HasNetworkInterface(
            NetworkConnectionType connectionType)
        {
            return connectionType == NetworkConnectionType.Carrier ||
                   connectionType == NetworkConnectionType.LocalAreaNetwork;
        }

        private static string BuildUnavailableDetail(
            ConnectivityAccessPolicy policy,
            ConnectivitySnapshot snapshot)
        {
            return policy.Validation == ConnectivityAccessPolicy.ValidationMode.LocalInterface
                ? "No usable network interface is available."
                : $"Connectivity probe reported '{snapshot.State}'.";
        }

        private static void ValidatePolicy(ConnectivityAccessPolicy policy)
        {
            if (policy == null)
            {
                throw new ArgumentNullException(nameof(policy));
            }

            policy.Validate();
        }

        private void ThrowIfDisposed()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(ConnectivityGate));
            }
        }
    }
}
