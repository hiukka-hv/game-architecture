using System;
using System.Threading;
using System.Threading.Tasks;
using UnityArchitect.Core.Async;
using UnityArchitect.Platforms.Unity.Lifecycle;
using UnityArchitect.Systems.Network;
using UnityArchitect.Systems.Threading;

namespace UnityArchitect.Platforms.Unity.Network
{
    internal sealed partial class UnityConnectivityMonitor :
        IConnectivityMonitor,
        IDisposable
    {
        private readonly object _snapshotGate = new object();
        private readonly INetworkStatus _networkStatus;
        private readonly IConnectivityProbe _probe;
        private readonly IUnityLifecycle _lifecycle;
        private readonly IMainThreadDispatcher _dispatcher;
        private readonly double _onlineCheckIntervalSeconds;
        private readonly double _offlineRetryIntervalSeconds;

        // Failed probes back off exponentially from the offline retry interval
        // up to this cap, so a captive portal or an unreachable endpoint does
        // not cost a request every few seconds for the whole session.
        internal const double MaximumOfflineRetrySeconds = 60d;
        private int _failedProbes;

        private ConnectivitySnapshot _current;
        private Task<ConnectivitySnapshot> _activeProbe;
        private TaskCompletionSource<ConnectivitySnapshot>
            _activeCompletion;
        private CancellationTokenSource _activeCancellation;
        private double _nextCheck;
        private bool _disposed;

        public ConnectivitySnapshot Current
        {
            get
            {
                lock (_snapshotGate)
                {
                    return _current;
                }
            }
        }

        public event Action<ConnectivitySnapshot> Changed;

        public UnityConnectivityMonitor(
            INetworkStatus networkStatus,
            IConnectivityProbe probe,
            IUnityLifecycle lifecycle,
            IMainThreadDispatcher dispatcher,
            ConnectivityMonitorOptions options)
        {
            _networkStatus = networkStatus
                ?? throw new ArgumentNullException(nameof(networkStatus));
            _probe = probe
                ?? throw new ArgumentNullException(nameof(probe));
            _lifecycle = lifecycle
                ?? throw new ArgumentNullException(nameof(lifecycle));
            _dispatcher = dispatcher
                ?? throw new ArgumentNullException(nameof(dispatcher));
            options = options
                ?? throw new ArgumentNullException(nameof(options));

            if (!_dispatcher.IsMainThread)
            {
                throw new InvalidOperationException(
                    "Unity connectivity monitor must be created on the Unity main thread.");
            }

            _onlineCheckIntervalSeconds =
                options.OnlineCheckInterval.TotalSeconds;
            _offlineRetryIntervalSeconds =
                options.OfflineRetryInterval.TotalSeconds;
            _current = new ConnectivitySnapshot(ConnectivityState.Unknown, _networkStatus.ConnectionType);

            _networkStatus.Changed += HandleNetworkChanged;
            _lifecycle.Updated += HandleUpdated;
            _lifecycle.FocusChanged += HandleFocusChanged;
            _lifecycle.PauseChanged += HandlePauseChanged;

            if (_networkStatus.HasNetworkInterface)
            {
                _ = StartProbeOnMainThread(showChecking: true);
            }
            else
            {
                Publish(new ConnectivitySnapshot( ConnectivityState.NoInterface, _networkStatus.ConnectionType));
                ScheduleNext(isOnline: false);
            }
        }

        public Task<ConnectivitySnapshot> CheckNowAsync(CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                return Task.FromCanceled<ConnectivitySnapshot>(cancellationToken);
            }

            if (_dispatcher.IsMainThread)
            {
                return AwaitWithCancellationAsync(StartProbeOnMainThread(showChecking: true), cancellationToken);
            }

            return CheckNowFromBackgroundAsync(cancellationToken);
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _networkStatus.Changed -= HandleNetworkChanged;
            _lifecycle.Updated -= HandleUpdated;
            _lifecycle.FocusChanged -= HandleFocusChanged;
            _lifecycle.PauseChanged -= HandlePauseChanged;

            CancellationTokenSource cancellation =
                _activeCancellation;
            TaskCompletionSource<ConnectivitySnapshot> completion =
                _activeCompletion;
            _activeProbe = null;
            _activeCompletion = null;
            _activeCancellation = null;

            cancellation?.Cancel();
            cancellation?.Dispose();
            completion?.TrySetCanceled();
            Changed = null;
        }

        private async Task<ConnectivitySnapshot>
            CheckNowFromBackgroundAsync(CancellationToken cancellationToken)
        {
            Task<ConnectivitySnapshot> sharedTask =
                await _dispatcher.InvokeAsync(() => StartProbeOnMainThread( showChecking: true), cancellationToken)
                    .ConfigureAwait(false);

            return await AwaitWithCancellationAsync(sharedTask, cancellationToken)
                .ConfigureAwait(false);
        }

        private void Publish(ConnectivitySnapshot snapshot)
        {
            bool changed;

            lock (_snapshotGate)
            {
                changed = _current != snapshot;
                _current = snapshot;
            }

            if (changed)
            {
                SafeEventInvoker.InvokeSafely(Changed, snapshot, null, UnityEngine.Debug.LogException);
            }
        }

        private static ConnectivityState MapState(ConnectivityProbeStatus status)
        {
            switch (status)
            {
                case ConnectivityProbeStatus.Online:
                    return ConnectivityState.Online;
                case ConnectivityProbeStatus.InternetUnreachable:
                    return ConnectivityState.InternetUnreachable;
                case ConnectivityProbeStatus.ServiceUnavailable:
                    return ConnectivityState.ServiceUnavailable;
                case ConnectivityProbeStatus.UnexpectedResponse:
                    return ConnectivityState.UnexpectedResponse;
                default:
                    return ConnectivityState.ProbeFailed;
            }
        }

        private static async Task<ConnectivitySnapshot>
            AwaitWithCancellationAsync(Task<ConnectivitySnapshot> task, CancellationToken cancellationToken)
        {
            if (!cancellationToken.CanBeCanceled ||
                task.IsCompleted)
            {
                return await task.ConfigureAwait(false);
            }

            TaskCompletionSource<bool> cancellation =
                new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

            using (cancellationToken.Register(() => cancellation.TrySetResult(true)))
            {
                Task winner = await Task.WhenAny(task, cancellation.Task)
                    .ConfigureAwait(false);

                if (!ReferenceEquals(winner, task))
                {
                    throw new OperationCanceledException(cancellationToken);
                }
            }

            return await task.ConfigureAwait(false);
        }
    }
}
