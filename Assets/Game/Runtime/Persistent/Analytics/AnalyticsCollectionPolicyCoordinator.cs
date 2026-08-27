using System;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Game.Persistent.Network;
using UnityArchitect.Platforms.Unity.Events;
using UnityArchitect.Platforms.Unity.Scene;
using UnityArchitect.Systems.Analytics;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.Network;
using UnityArchitect.Systems.RemoteConfig;

namespace Game.Persistent
{
    internal sealed class AnalyticsCollectionPolicyCoordinator :
        ISceneServiceLifetime
    {
        private readonly object _sync = new object();
        private readonly bool _localCollectionEnabled;
        private readonly BoolVariable _operationalCollectionEnabled;
        private readonly IAnalyticsService _analytics;
        private readonly IRemoteConfigService _remoteConfig;
        private readonly IConnectivityGate _connectivityGate;
        private readonly ILogService _logging;

        private IScriptableSubscription _policySubscription;
        private CancellationTokenSource _lifetimeSource;
        private Task _recoveryTask;
        private bool _recoveryRequested;
        private bool _analyticsStartupAttempted;
        private bool _hasStableConnectivityState;
        private bool _wasOnline;
        private bool _initialized;

        public AnalyticsCollectionPolicyCoordinator(
            bool localCollectionEnabled,
            BoolVariable operationalCollectionEnabled,
            IAnalyticsService analytics,
            IRemoteConfigService remoteConfig,
            IConnectivityGate connectivityGate,
            ILogService logging)
        {
            _localCollectionEnabled = localCollectionEnabled;
            _operationalCollectionEnabled =
                operationalCollectionEnabled ??
                throw new ArgumentNullException(
                    nameof(operationalCollectionEnabled));
            _analytics = analytics ??
                throw new ArgumentNullException(nameof(analytics));
            _remoteConfig = remoteConfig ??
                throw new ArgumentNullException(nameof(remoteConfig));
            _connectivityGate = connectivityGate ??
                throw new ArgumentNullException(nameof(connectivityGate));
            _logging = (logging ??
                throw new ArgumentNullException(nameof(logging)))
                .For<AnalyticsCollectionPolicyCoordinator>();
        }

        public async UniTask InitializeAsync(
            CancellationToken cancellationToken = default)
        {
            if (_initialized)
            {
                return;
            }

            cancellationToken.ThrowIfCancellationRequested();
            _lifetimeSource = new CancellationTokenSource();
            _policySubscription = _operationalCollectionEnabled
                .SubscribeChanged(
                    OnOperationalCollectionChanged,
                    owner: _operationalCollectionEnabled,
                    description: "Analytics operational collection policy");
            _analytics.Changed += OnAnalyticsChanged;
            _connectivityGate.Changed += OnConnectivityChanged;
            _initialized = true;

            ObserveConnectivity(_connectivityGate.Current);

            try
            {
                await ApplyOperationalPolicyAsync(cancellationToken);
                ObserveAnalyticsState(_analytics.Current);
            }
            catch
            {
                await ShutdownAsync(CancellationToken.None);
                throw;
            }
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
            _policySubscription?.Dispose();
            _policySubscription = null;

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
                    // The operation observer already reported the failure;
                    // shutdown must still release every subscription.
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

        private void OnOperationalCollectionChanged(bool isEnabled)
        {
            ObserveOperation(
                ApplyOperationalPolicyAsync(
                    isEnabled,
                    GetLifetimeToken()),
                "Applying the Analytics operational policy failed.");
        }

        private void OnAnalyticsChanged(AnalyticsServiceSnapshot snapshot)
        {
            ObserveAnalyticsState(snapshot);
        }

        private void OnConnectivityChanged(ConnectivitySnapshot snapshot)
        {
            bool becameOnline = ObserveConnectivity(snapshot);

            if (becameOnline)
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
                ObserveOperation(
                    operation,
                    "Analytics online recovery failed.");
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
                    try
                    {
                        await _remoteConfig
                            .RefreshAsync(cancellationToken);
                    }
                    catch (OperationCanceledException)
                        when (cancellationToken.IsCancellationRequested)
                    {
                        throw;
                    }
                    catch (Exception exception)
                    {
                        _logging.Warning(
                            "Remote Config recovery retained the current " +
                            "defaults or last-known-good values.",
                            exception);
                    }

                    await ApplyOperationalPolicyAsync(cancellationToken);

                    try
                    {
                        await _analytics
                            .InitializeAsync(cancellationToken);
                        await _analytics
                            .FlushAsync(cancellationToken);
                    }
                    catch (OperationCanceledException)
                        when (cancellationToken.IsCancellationRequested)
                    {
                        throw;
                    }
                    catch (Exception exception)
                    {
                        _logging.Warning(
                            "Analytics remained degraded after connectivity " +
                            "recovery and will retry on the next recovery " +
                            "transition.",
                            exception);
                    }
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
                        followUp = RecoverOwnedAsync(
                            _lifetimeSource.Token);
                        _recoveryTask = followUp;
                    }
                }

                if (followUp != null)
                {
                    ObserveOperation(
                        followUp,
                        "Analytics online recovery failed.");
                }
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

        private Task ApplyOperationalPolicyAsync(
            CancellationToken cancellationToken)
        {
            return ApplyOperationalPolicyAsync(
                _operationalCollectionEnabled.Value,
                cancellationToken);
        }

        private Task ApplyOperationalPolicyAsync(
            bool operationalCollectionEnabled,
            CancellationToken cancellationToken)
        {
            return _analytics.SetCollectionEnabledAsync(
                _localCollectionEnabled &&
                operationalCollectionEnabled,
                cancellationToken);
        }

        private CancellationToken GetLifetimeToken()
        {
            return _lifetimeSource?.Token ?? CancellationToken.None;
        }

        private void ObserveOperation(
            Task operation,
            string failureMessage)
        {
            if (operation == null)
            {
                return;
            }

            _ = operation.ContinueWith(
                task =>
                {
                    Exception exception = task.Exception?.GetBaseException();
                    if (exception != null)
                    {
                        _logging.Warning(failureMessage, exception);
                    }
                },
                CancellationToken.None,
                TaskContinuationOptions.ExecuteSynchronously |
                TaskContinuationOptions.OnlyOnFaulted,
                TaskScheduler.Default);
        }
    }
}
