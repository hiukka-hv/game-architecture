using System;
using System.Threading;
using System.Threading.Tasks;
using Game.Persistent;
using Game.Persistent.Network;
using NUnit.Framework;
using UnityArchitect.Systems.Advertising;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.Network;

namespace Game.Tests.Persistent.Advertising
{
    public sealed class AdvertisingRecoveryCoordinatorTests
    {
        private AdvertisingServiceState _state;
        private bool _canRequestAds;
        private int _initializeCalls;
        private int _reloadCalls;
        private bool _hasUnavailable;
        private double _now;
        private FakeGate _gate;
        private AdvertisingRecoveryCoordinator _coordinator;

        [SetUp]
        public void SetUp()
        {
            _state = AdvertisingServiceState.Failed;
            _canRequestAds = false;
            _initializeCalls = 0;
            _reloadCalls = 0;
            _hasUnavailable = false;
            _now = 100d;
            _gate = new FakeGate(Offline());
            _coordinator = new AdvertisingRecoveryCoordinator(
                () => _state,
                () => _canRequestAds,
                _ =>
                {
                    _initializeCalls++;
                    return Task.CompletedTask;
                },
                () => _hasUnavailable,
                _ =>
                {
                    _reloadCalls++;
                    return Task.CompletedTask;
                },
                _gate,
                null,
                () => _now,
                new NullLog());
            _coordinator.InitializeAsync().GetAwaiter().GetResult();
        }

        [TearDown]
        public void TearDown()
        {
            _coordinator.ShutdownAsync().GetAwaiter().GetResult();
        }

        [Test]
        public async Task Reconnect_WhenAdvertisingFailed_RetriesOnce()
        {
            _gate.Publish(Online());
            await WaitUntilAsync(() => _initializeCalls == 1);

            Assert.That(_initializeCalls, Is.EqualTo(1));
        }

        [Test]
        public async Task Reconnect_WhenPlacementGaveUpLoading_ReloadsIt()
        {
            _state = AdvertisingServiceState.Ready;
            _hasUnavailable = true;
            _gate.Publish(Online());
            await WaitUntilAsync(() => _reloadCalls == 1);

            Assert.That(_initializeCalls, Is.Zero);
        }

        [Test]
        public async Task Reconnect_WhenStartEndedUnableToRequestAds_InitializesAgain()
        {
            _state = AdvertisingServiceState.Degraded;
            _gate.Publish(Online());
            await WaitUntilAsync(() => _initializeCalls == 1);

            Assert.That(_reloadCalls, Is.Zero);
        }

        [Test]
        public async Task Reconnect_WhenDegradedButAbleToRequestAds_DoesNothing()
        {
            _state = AdvertisingServiceState.Degraded;
            _canRequestAds = true;
            _gate.Publish(Online());
            await Task.Delay(50);

            Assert.That(_initializeCalls, Is.Zero);
        }

        [Test]
        public async Task Reconnect_WhenAdvertisingIsReady_DoesNothing()
        {
            _state = AdvertisingServiceState.Ready;
            _canRequestAds = true;
            _gate.Publish(Online());
            await Task.Delay(50);

            Assert.That(_initializeCalls, Is.Zero);
        }

        [Test]
        public async Task RepeatedReconnects_AreThrottled()
        {
            _gate.Publish(Online());
            await WaitUntilAsync(() => _initializeCalls == 1);

            _gate.Publish(Offline());
            _gate.Publish(Online());
            await Task.Delay(50);
            Assert.That(_initializeCalls, Is.EqualTo(1));

            _now += AdvertisingRecoveryCoordinator.MinimumRetryIntervalSeconds;
            _gate.Publish(Offline());
            _gate.Publish(Online());
            await WaitUntilAsync(() => _initializeCalls == 2);
            Assert.That(_initializeCalls, Is.EqualTo(2));
        }

        [Test]
        public async Task Resume_WhileOnline_Retries_AndWhileOffline_DoesNot()
        {
            _coordinator.OnResumed();
            await Task.Delay(50);
            Assert.That(_initializeCalls, Is.Zero);

            _gate.Publish(Online());
            await WaitUntilAsync(() => _initializeCalls == 1);

            _now += AdvertisingRecoveryCoordinator.MinimumRetryIntervalSeconds;
            _coordinator.OnResumed();
            await WaitUntilAsync(() => _initializeCalls == 2);
            Assert.That(_initializeCalls, Is.EqualTo(2));
        }

        [Test]
        public async Task CheckingState_IsNotTreatedAsReconnect()
        {
            _gate.Publish(new ConnectivitySnapshot(
                ConnectivityState.Checking,
                NetworkConnectionType.LocalAreaNetwork));
            await Task.Delay(50);

            Assert.That(_initializeCalls, Is.Zero);
        }

        private static async Task WaitUntilAsync(Func<bool> condition)
        {
            for (int attempt = 0; attempt < 200; attempt++)
            {
                if (condition())
                {
                    return;
                }

                await Task.Delay(5);
            }

            Assert.Fail("Condition was not reached.");
        }

        private static ConnectivitySnapshot Offline() =>
            new ConnectivitySnapshot(
                ConnectivityState.InternetUnreachable,
                NetworkConnectionType.LocalAreaNetwork);

        private static ConnectivitySnapshot Online() =>
            new ConnectivitySnapshot(
                ConnectivityState.Online,
                NetworkConnectionType.LocalAreaNetwork,
                204L);

        private sealed class FakeGate : IConnectivityGate
        {
            public FakeGate(ConnectivitySnapshot current)
            {
                Current = current;
            }

            public ConnectivitySnapshot Current { get; private set; }

            public event Action<ConnectivitySnapshot> Changed;

            public IConnectivityGate.AccessResult Evaluate(
                ConnectivityAccessPolicy policy,
                ConnectivitySnapshot snapshot) =>
                new IConnectivityGate.AccessResult(
                    IConnectivityGate.AccessDecision.Allowed,
                    snapshot);

            public Task<IConnectivityGate.AccessResult> EvaluateAsync(
                ConnectivityAccessPolicy policy,
                CancellationToken cancellationToken = default) =>
                Task.FromResult(Evaluate(policy, Current));

            public void Publish(ConnectivitySnapshot snapshot)
            {
                Current = snapshot;
                Changed?.Invoke(snapshot);
            }
        }

        private sealed class NullLog : ILogService
        {
            public ILogService ForSource(string source) => this;
            public bool IsEnabled(LogLevel level) => true;
            public void Log(LogLevel level, string message) { }
            public void Log(LogLevel level, string message, Exception exception) { }
        }
    }
}
