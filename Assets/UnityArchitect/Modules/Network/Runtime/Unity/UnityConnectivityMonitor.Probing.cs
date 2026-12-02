using System;
using System.Threading;
using System.Threading.Tasks;
using UnityArchitect.Platforms.Unity.Lifecycle;
using UnityArchitect.Systems.Network;
using UnityArchitect.Systems.Threading;

namespace UnityArchitect.Platforms.Unity.Network
{
    internal sealed partial class UnityConnectivityMonitor
    {
        private Task<ConnectivitySnapshot> StartProbeOnMainThread(bool showChecking)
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
                    new ConnectivitySnapshot(ConnectivityState.NoInterface, _networkStatus.ConnectionType);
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
                Publish(new ConnectivitySnapshot( ConnectivityState.Checking, _networkStatus.ConnectionType));
            }

            CancellationTokenSource cancellation =
                new CancellationTokenSource();
            TaskCompletionSource<ConnectivitySnapshot> completion =
                new TaskCompletionSource<ConnectivitySnapshot>(TaskCreationOptions.RunContinuationsAsynchronously);

            _activeCancellation = cancellation;
            _activeCompletion = completion;
            _activeProbe = completion.Task;
            _ = RunProbeAsync(completion, cancellation, cancellation.Token);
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
                result = new ConnectivityProbeResult(ConnectivityProbeStatus.Failed, detail: exception.Message);
            }

            PostProbeResult(completion, cancellation, result);
        }

        private void PostProbeResult(
            TaskCompletionSource<ConnectivitySnapshot> completion,
            CancellationTokenSource cancellation,
            ConnectivityProbeResult result)
        {
            Action finish = () =>
                FinishProbeOnMainThread(completion, cancellation, result);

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
                FinishCancellationOnMainThread(completion, cancellation);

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
                snapshot = new ConnectivitySnapshot(ConnectivityState.NoInterface, _networkStatus.ConnectionType);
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

        private bool OwnsProbe(TaskCompletionSource<ConnectivitySnapshot> completion)
        {
            return ReferenceEquals(_activeCompletion, completion);
        }

        private void ClearActiveProbe()
        {
            _activeProbe = null;
            _activeCompletion = null;
            _activeCancellation = null;
        }

        private void CancelActiveProbe(ConnectivitySnapshot replacement)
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
    }
}
