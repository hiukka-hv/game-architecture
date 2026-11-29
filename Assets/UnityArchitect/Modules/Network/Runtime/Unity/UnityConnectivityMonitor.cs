using System;
using System.Threading;
using System.Threading.Tasks;
using UnityArchitect.Platforms.Unity.Lifecycle;
using UnityArchitect.Systems.Network;
using UnityArchitect.Systems.Threading;

namespace UnityArchitect.Platforms.Unity.Network
{
    internal sealed class UnityConnectivityMonitor :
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
            _current = new ConnectivitySnapshot(
                ConnectivityState.Unknown,
                _networkStatus.ConnectionType);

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
                Publish(
                    new ConnectivitySnapshot(
                        ConnectivityState.NoInterface,
                        _networkStatus.ConnectionType));
                ScheduleNext(isOnline: false);
            }
        }

        public Task<ConnectivitySnapshot> CheckNowAsync(
            CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                return Task.FromCanceled<ConnectivitySnapshot>(
                    cancellationToken);
            }

            if (_dispatcher.IsMainThread)
            {
                return AwaitWithCancellationAsync(
                    StartProbeOnMainThread(showChecking: true),
                    cancellationToken);
            }

            return CheckNowFromBackgroundAsync(
                cancellationToken);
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
            CheckNowFromBackgroundAsync(
                CancellationToken cancellationToken)
        {
            Task<ConnectivitySnapshot> sharedTask =
                await _dispatcher.InvokeAsync(
                        () => StartProbeOnMainThread(
                            showChecking: true),
                        cancellationToken)
                    .ConfigureAwait(false);

            return await AwaitWithCancellationAsync(
                    sharedTask,
                    cancellationToken)
                .ConfigureAwait(false);
        }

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
                Publish(
                    new ConnectivitySnapshot(
                        ConnectivityState.NoInterface,
                        _networkStatus.ConnectionType));
                ScheduleNext(isOnline: false);
                return;
            }

            _ = StartProbeOnMainThread(showChecking: false);
        }

        private void HandleNetworkChanged(
            NetworkConnectionType connectionType)
        {
            if (_disposed)
            {
                return;
            }

            _failedProbes = 0;

            if (!_networkStatus.HasNetworkInterface)
            {
                Publish(
                    new ConnectivitySnapshot(
                        ConnectivityState.NoInterface,
                        connectionType));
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
                Publish(
                    new ConnectivitySnapshot(
                        ConnectivityState.NoInterface,
                        _networkStatus.ConnectionType));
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

        private Task<ConnectivitySnapshot> StartProbeOnMainThread(
            bool showChecking)
        {
            if (_disposed)
            {
                return Task.FromException<ConnectivitySnapshot>(
                    new ObjectDisposedException(
                        nameof(UnityConnectivityMonitor)));
            }

            if (!_dispatcher.IsMainThread)
            {
                return Task.FromException<ConnectivitySnapshot>(
                    new InvalidOperationException(
                        "Connectivity checks must be scheduled on the Unity main thread."));
            }

            if (!_networkStatus.HasNetworkInterface)
            {
                ConnectivitySnapshot noInterface =
                    new ConnectivitySnapshot(
                        ConnectivityState.NoInterface,
                        _networkStatus.ConnectionType);
                Publish(noInterface);
                ScheduleNext(isOnline: false);
                return Task.FromResult(noInterface);
            }

            if (_activeProbe != null)
            {
                return _activeProbe;
            }

            if (showChecking)
            {
                Publish(
                    new ConnectivitySnapshot(
                        ConnectivityState.Checking,
                        _networkStatus.ConnectionType));
            }

            CancellationTokenSource cancellation =
                new CancellationTokenSource();
            TaskCompletionSource<ConnectivitySnapshot> completion =
                new TaskCompletionSource<ConnectivitySnapshot>(
                    TaskCreationOptions.RunContinuationsAsynchronously);

            _activeCancellation = cancellation;
            _activeCompletion = completion;
            _activeProbe = completion.Task;
            _ = RunProbeAsync(
                completion,
                cancellation,
                cancellation.Token);
            return completion.Task;
        }

        private async Task RunProbeAsync(
            TaskCompletionSource<ConnectivitySnapshot> completion,
            CancellationTokenSource cancellation,
            CancellationToken cancellationToken)
        {
            ConnectivityProbeResult result;

            try
            {
                result = await _probe
                    .CheckAsync(cancellationToken)
                    .ConfigureAwait(false);
            }
            catch (OperationCanceledException)
                when (cancellationToken.IsCancellationRequested)
            {
                PostProbeCancellation(completion, cancellation);
                return;
            }
            catch (Exception exception)
            {
                result = new ConnectivityProbeResult(
                    ConnectivityProbeStatus.Failed,
                    detail: exception.Message);
            }

            PostProbeResult(completion, cancellation, result);
        }

        private void PostProbeResult(
            TaskCompletionSource<ConnectivitySnapshot> completion,
            CancellationTokenSource cancellation,
            ConnectivityProbeResult result)
        {
            Action finish = () =>
                FinishProbeOnMainThread(
                    completion,
                    cancellation,
                    result);

            if (_dispatcher.IsMainThread)
            {
                finish();
                return;
            }

            if (!_dispatcher.TryPost(finish))
            {
                completion.TrySetException(
                    new InvalidOperationException(
                        "Unity main-thread dispatcher stopped before the connectivity result could be published."));
            }
        }

        private void PostProbeCancellation(
            TaskCompletionSource<ConnectivitySnapshot> completion,
            CancellationTokenSource cancellation)
        {
            Action finish = () =>
                FinishCancellationOnMainThread(
                    completion,
                    cancellation);

            if (_dispatcher.IsMainThread)
            {
                finish();
                return;
            }

            if (!_dispatcher.TryPost(finish))
            {
                completion.TrySetCanceled();
            }
        }

        private void FinishProbeOnMainThread(
            TaskCompletionSource<ConnectivitySnapshot> completion,
            CancellationTokenSource cancellation,
            ConnectivityProbeResult result)
        {
            if (!OwnsProbe(completion))
            {
                cancellation.Dispose();
                return;
            }

            ClearActiveProbe();
            cancellation.Dispose();

            if (_disposed)
            {
                completion.TrySetCanceled();
                return;
            }

            ConnectivitySnapshot snapshot;

            if (!_networkStatus.HasNetworkInterface)
            {
                snapshot = new ConnectivitySnapshot(
                    ConnectivityState.NoInterface,
                    _networkStatus.ConnectionType);
            }
            else
            {
                snapshot = new ConnectivitySnapshot(
                    MapState(result.Status),
                    _networkStatus.ConnectionType,
                    result.ResponseCode,
                    result.Detail);
            }

            Publish(snapshot);
            ScheduleAfterProbe(snapshot.IsOnline);
            completion.TrySetResult(snapshot);
        }

        private void FinishCancellationOnMainThread(
            TaskCompletionSource<ConnectivitySnapshot> completion,
            CancellationTokenSource cancellation)
        {
            if (!OwnsProbe(completion))
            {
                cancellation.Dispose();
                return;
            }

            ClearActiveProbe();
            cancellation.Dispose();

            if (_disposed)
            {
                completion.TrySetCanceled();
                return;
            }

            completion.TrySetResult(Current);
        }

        private bool OwnsProbe(
            TaskCompletionSource<ConnectivitySnapshot> completion)
        {
            return ReferenceEquals(
                _activeCompletion,
                completion);
        }

        private void ClearActiveProbe()
        {
            _activeProbe = null;
            _activeCompletion = null;
            _activeCancellation = null;
        }

        private void CancelActiveProbe(
            ConnectivitySnapshot replacement)
        {
            CancellationTokenSource cancellation =
                _activeCancellation;
            TaskCompletionSource<ConnectivitySnapshot> completion =
                _activeCompletion;

            if (cancellation == null || completion == null)
            {
                return;
            }

            ClearActiveProbe();
            cancellation.Cancel();
            cancellation.Dispose();
            completion.TrySetResult(replacement);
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
                Changed?.Invoke(snapshot);
            }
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
                GetOfflineRetryDelaySeconds(
                    _offlineRetryIntervalSeconds,
                    _failedProbes);
        }

        internal static double GetOfflineRetryDelaySeconds(
            double baseSeconds,
            int failedProbes)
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

        private static ConnectivityState MapState(
            ConnectivityProbeStatus status)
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
            AwaitWithCancellationAsync(
                Task<ConnectivitySnapshot> task,
                CancellationToken cancellationToken)
        {
            if (!cancellationToken.CanBeCanceled ||
                task.IsCompleted)
            {
                return await task.ConfigureAwait(false);
            }

            TaskCompletionSource<bool> cancellation =
                new TaskCompletionSource<bool>(
                    TaskCreationOptions.RunContinuationsAsynchronously);

            using (cancellationToken.Register(
                () => cancellation.TrySetResult(true)))
            {
                Task winner = await Task.WhenAny(
                        task,
                        cancellation.Task)
                    .ConfigureAwait(false);

                if (!ReferenceEquals(winner, task))
                {
                    throw new OperationCanceledException(
                        cancellationToken);
                }
            }

            return await task.ConfigureAwait(false);
        }
    }
}
