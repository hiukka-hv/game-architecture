using System;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Game.Persistent.Network;
using UnityArchitect.Platforms.Unity.Scene;
using UnityArchitect.Systems.Analytics;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.Network;
using UnityArchitect.Systems.RemoteConfig;

namespace Game.Persistent
{
    internal sealed class AnalyticsConnectivityRecoveryCoordinator :
        ISceneServiceLifetime
    {
        private readonly object _sync = new object();
        private readonly AnalyticsCollectionPolicyCoordinator _policy;
        private readonly IAnalyticsService _analytics;
        private readonly IRemoteConfigService _remoteConfig;
        private readonly IConnectivityGate _connectivityGate;
        private readonly ILogService _logging;

        private CancellationTokenSource _lifetimeSource;
        private Task _recoveryTask;
        private bool _recoveryRequested;
        private bool _analyticsStartupAttempted;
        private bool _hasStableConnectivityState;
        private bool _wasOnline;
        private bool _initialized;

        public AnalyticsConnectivityRecoveryCoordinator(
            AnalyticsCollectionPolicyCoordinator policy,
            IAnalyticsService analytics,
            IRemoteConfigService remoteConfig,
            IConnectivityGate connectivityGate,
            ILogService logging)
        {
            _policy = policy ??
                throw new ArgumentNullException(nameof(policy));
            _analytics = analytics ??
                throw new ArgumentNullException(nameof(analytics));
            _remoteConfig = remoteConfig ??
                throw new ArgumentNullException(nameof(remoteConfig));
            _connectivityGate = connectivityGate ??
                throw new ArgumentNullException(nameof(connectivityGate));
            _logging = (logging ??
                throw new ArgumentNullException(nameof(logging)))
                .For<AnalyticsConnectivityRecoveryCoordinator>();
        }

        public UniTask InitializeAsync(
            CancellationToken cancellationToken = default)
        {
            if (_initialized)
            {
                return UniTask.CompletedTask;
            }

            cancellationToken.ThrowIfCancellationRequested();
            _lifetimeSource = new CancellationTokenSource();
            _analytics.Changed += OnAnalyticsChanged;
            _connectivityGate.Changed += OnConnectivityChanged;
            _initialized = true;
            ObserveConnectivity(_connectivityGate.Current);
            ObserveAnalyticsState(_analytics.Current);
            return UniTask.CompletedTask;
        }

        public async UniTask ShutdownAsync(
            CancellationToken cancellationToken = default)
        {
            if (!_initialized)
            {
                return;
            }

            _connectivityGate.Changed -= OnConnectivityChanged;
            _analytics.Changed -= OnAnalyticsChanged;

            CancellationTokenSource lifetimeSource = _lifetimeSource;
            _lifetimeSource = null;
            lifetimeSource?.Cancel();

            Task recoveryTask;

            lock (_sync)
            {
                _recoveryRequested = false;
                recoveryTask = _recoveryTask;
            }

            if (recoveryTask != null)
            {
                try
                {
                    await recoveryTask.AsUniTask();
                }
                catch (OperationCanceledException)
                {
                    // Scope shutdown owns cancellation of recovery work.
                }
                catch
                {
                    // The observer reports failure; cleanup must continue.
                }
            }

            lifetimeSource?.Dispose();

            lock (_sync)
            {
                _recoveryTask = null;
            }

            _analyticsStartupAttempted = false;
            _hasStableConnectivityState = false;
            _wasOnline = false;
            _initialized = false;
        }

        private void OnAnalyticsChanged(AnalyticsServiceSnapshot snapshot)
        {
            ObserveAnalyticsState(snapshot);
        }

        private void OnConnectivityChanged(ConnectivitySnapshot snapshot)
        {
            if (ObserveConnectivity(snapshot))
            {
                RequestRecovery();
            }
        }

        private void ObserveAnalyticsState(AnalyticsServiceSnapshot snapshot)
        {
            if (snapshot == null ||
                snapshot.State == AnalyticsServiceState.Uninitialized ||
                snapshot.State == AnalyticsServiceState.Disposed)
            {
                return;
            }

            bool requestRecovery;

            lock (_sync)
            {
                bool wasStartupAttempted = _analyticsStartupAttempted;
                _analyticsStartupAttempted = true;
                requestRecovery = !wasStartupAttempted &&
                    _remoteConfig.HasRemoteSource &&
                    _wasOnline &&
                    !string.IsNullOrWhiteSpace(_remoteConfig.LastError);
            }

            if (requestRecovery)
            {
                RequestRecovery();
            }
        }

        private bool ObserveConnectivity(ConnectivitySnapshot snapshot)
        {
            if (snapshot.State == ConnectivityState.Unknown ||
                snapshot.State == ConnectivityState.Checking)
            {
                return false;
            }

            lock (_sync)
            {
                bool becameOnline = snapshot.IsOnline &&
                    (!_hasStableConnectivityState || !_wasOnline);
                _hasStableConnectivityState = true;
                _wasOnline = snapshot.IsOnline;
                return becameOnline;
            }
        }

        private void RequestRecovery()
        {
            Task operation;
            bool startedOperation = false;

            lock (_sync)
            {
                if (!_initialized ||
                    !_analyticsStartupAttempted ||
                    !_remoteConfig.HasRemoteSource ||
                    !_wasOnline ||
                    _lifetimeSource == null ||
                    _lifetimeSource.IsCancellationRequested)
                {
                    return;
                }

                _recoveryRequested = true;
                operation = _recoveryTask;

                if (operation == null)
                {
                    operation = RecoverOwnedAsync(_lifetimeSource.Token);
                    _recoveryTask = operation;
                    startedOperation = true;
                }
            }

            if (startedOperation)
            {
                ObserveOperation(operation);
            }
        }

        private async Task RecoverOwnedAsync(
            CancellationToken cancellationToken)
        {
            await Task.Yield();
            Task followUp = null;

            try
            {
                while (TakeRecoveryRequest())
                {
                    await RefreshRemoteConfigAsync(cancellationToken);
                    await _policy.ApplyAsync(cancellationToken);
                    await RestoreAnalyticsAsync(cancellationToken);
                }
            }
            finally
            {
                lock (_sync)
                {
                    _recoveryTask = null;

                    if (_recoveryRequested &&
                        _initialized &&
                        _lifetimeSource != null &&
                        !_lifetimeSource.IsCancellationRequested)
                    {
                        followUp = RecoverOwnedAsync(_lifetimeSource.Token);
                        _recoveryTask = followUp;
                    }
                }

                if (followUp != null)
                {
                    ObserveOperation(followUp);
                }
            }
        }

        private async Task RefreshRemoteConfigAsync(CancellationToken cancellationToken)
        {
            try
            {
                await _remoteConfig.RefreshAsync(cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                _logging.Warning(
                    "Remote Config recovery retained the current defaults or last-known-good values.",
                    exception);
            }
        }

        private async Task RestoreAnalyticsAsync(CancellationToken cancellationToken)
        {
            try
            {
                await _analytics.InitializeAsync(cancellationToken);
                await _analytics.FlushAsync(cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                _logging.Warning(
                    "Analytics remained degraded after connectivity recovery and will retry on the next transition.",
                    exception);
            }
        }

        private bool TakeRecoveryRequest()
        {
            lock (_sync)
            {
                if (!_recoveryRequested)
                {
                    return false;
                }

                _recoveryRequested = false;
                return true;
            }
        }

        private void ObserveOperation(Task operation)
        {
            _ = operation.ContinueWith(
                task =>
                {
                    Exception exception = task.Exception?.GetBaseException();
                    if (exception != null)
                    {
                        _logging.Warning(
                            "Analytics online recovery failed.",
                            exception);
                    }
                },
                CancellationToken.None,
                TaskContinuationOptions.ExecuteSynchronously |
                TaskContinuationOptions.OnlyOnFaulted,
                TaskScheduler.Default);
        }
    }
}
