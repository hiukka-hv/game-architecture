using System;
using System.Threading;
using System.Threading.Tasks;
using Game.Persistent.IAP;
using Game.Persistent.Network;
using Game.Tests.Rewards;
using NUnit.Framework;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.Lifecycle;
using UnityArchitect.Systems.IAP;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.Network;
using UnityArchitect.Systems.Save;

namespace Game.Tests.Persistent.IAP
{
    [Timeout(5000)]
    public sealed class IAPPurchaseReportRetryTests
    {
        private static readonly TimeSpan Never = TimeSpan.FromMinutes(10);

        private IApplication _application;
        private IAPPurchaseReportQueue _queue;
        private Reporter _reporter;
        private Gate _gate;
        private Lifecycle _lifecycle;
        private IAPPurchaseReportRetry _retry;

        [SetUp]
        public void SetUp()
        {
            var builder = new ApplicationBuilder();
            builder.Services.AddSingleton<ISaveStorage>(new RewardServiceTests.MemoryStorage());
            builder.Services.AddSingleton<ISaveSerializer>(new RewardServiceTests.Serializer());
            builder.Modules.Add(new SaveModule());
            _application = builder.Build();
            _reporter = new Reporter();
            _gate = new Gate();
            _lifecycle = new Lifecycle();
            _queue = new IAPPurchaseReportQueue(_application.Services.GetRequiredService<IVersionedSaveService>(),
                "iap_reports", _reporter, new NoopLog());
        }

        [TearDown]
        public void TearDown() => _application.Dispose();

        [Test]
        public async Task WaitingReports_AreSentAgainUntilTheBackendTakesThem()
        {
            _reporter.Failures = 3;
            await _queue.EnqueueAsync(Report());
            Start(TimeSpan.FromMilliseconds(1));

            await WaitUntilAsync(() => _queue.Count == 0);

            Assert.That(_reporter.Calls, Is.EqualTo(4));
            await _retry.ShutdownAsync();
        }

        [Test]
        public async Task ReconnectAndResume_SendAtOnce_AndANewProbeDoesNot()
        {
            _reporter.Failures = 1;
            await _queue.EnqueueAsync(Report());
            Start(Never);

            _gate.Publish(ConnectivityState.Checking);
            await Task.Delay(50);
            Assert.That(_reporter.Calls, Is.Zero);

            _gate.Publish(ConnectivityState.Online);
            await WaitUntilAsync(() => _reporter.Calls == 1);
            _gate.Publish(ConnectivityState.Checking);
            _gate.Publish(ConnectivityState.Online);
            await Task.Delay(50);
            Assert.That(_reporter.Calls, Is.EqualTo(1), "it was online all along");

            _lifecycle.Resume();
            await WaitUntilAsync(() => _queue.Count == 0);
            await _retry.ShutdownAsync();
        }

        [Test]
        public async Task APurchaseThatFailsToReportLater_IsTriedAgain()
        {
            Start(TimeSpan.FromMilliseconds(1));
            await Task.Delay(50);
            _reporter.Failures = 1;
            await _queue.EnqueueAsync(Report());

            await _queue.FlushAsync();

            await WaitUntilAsync(() => _queue.Count == 0);
            await _retry.ShutdownAsync();
        }

        [Test]
        public async Task Shutdown_StopsSendingAndListening()
        {
            await _queue.EnqueueAsync(Report());
            Start(Never);
            await _retry.ShutdownAsync();

            _gate.Publish(ConnectivityState.Online);
            _lifecycle.Resume();
            await Task.Delay(50);

            Assert.That(_reporter.Calls, Is.Zero);
        }

        [TestCase(0, 10d)]
        [TestCase(1, 20d)]
        [TestCase(5, 300d)]
        [TestCase(500, 300d)]
        public void DelayOf_GrowsToFiveMinutes(int attempt, double seconds)
        {
            Assert.That(IAPPurchaseReportRetry.DelayOf(attempt).TotalSeconds, Is.EqualTo(seconds));
        }

        private void Start(TimeSpan delay)
        {
            _retry = new IAPPurchaseReportRetry(_queue, _gate, _lifecycle, new NoopLog(), _ => delay);
            _retry.InitializeAsync().GetAwaiter().GetResult();
        }

        private static async Task WaitUntilAsync(Func<bool> condition)
        {
            for (int attempt = 0; attempt < 200 && !condition(); attempt++)
            {
                await Task.Delay(5);
            }

            Assert.That(condition(), Is.True, "Condition was not reached.");
        }

        private static IAPPurchaseReport Report() =>
            new IAPPurchaseReport { OrderId = "order-1", ProductId = "coins", Receipt = "receipt" };

        private sealed class Reporter : IIAPPurchaseReporter
        {
            public int Failures;
            public int Calls;

            public Task<IAPPurchaseReportOutcome> ReportAsync(IAPPurchaseReport report,
                CancellationToken cancellationToken)
            {
                Calls++;
                return Task.FromResult(Failures-- > 0
                    ? IAPPurchaseReportOutcome.RetryLater
                    : IAPPurchaseReportOutcome.Sent);
            }
        }

        private sealed class Gate : IConnectivityGate
        {
            public ConnectivitySnapshot Current { get; private set; } = Snapshot(ConnectivityState.InternetUnreachable);

            public event Action<ConnectivitySnapshot> Changed;

            public void Publish(ConnectivityState state)
            {
                Current = Snapshot(state);
                Changed?.Invoke(Current);
            }

            public IConnectivityGate.AccessResult Evaluate(ConnectivityAccessPolicy policy,
                ConnectivitySnapshot snapshot) =>
                new IConnectivityGate.AccessResult(IConnectivityGate.AccessDecision.Allowed, snapshot);

            public Task<IConnectivityGate.AccessResult> EvaluateAsync(ConnectivityAccessPolicy policy,
                CancellationToken cancellationToken = default) => Task.FromResult(Evaluate(policy, Current));

            private static ConnectivitySnapshot Snapshot(ConnectivityState state) =>
                state == ConnectivityState.Online
                    ? new ConnectivitySnapshot(state, NetworkConnectionType.LocalAreaNetwork, 204L)
                    : new ConnectivitySnapshot(state, NetworkConnectionType.LocalAreaNetwork);
        }

        private sealed class Lifecycle : IUnityLifecycle
        {
            public bool HasFocus => true;
            public bool IsPaused => false;
            public bool IsQuitting => false;

            public event Action<bool> PauseChanged;
            public event Action Updated { add { } remove { } }
            public event Action LateUpdated { add { } remove { } }
            public event Action FixedUpdated { add { } remove { } }
            public event Action<bool> FocusChanged { add { } remove { } }
            public event Action LowMemory { add { } remove { } }
            public event Action Quitting { add { } remove { } }

            public void Resume() => PauseChanged?.Invoke(false);
        }

        private sealed class NoopLog : ILogService
        {
            public ILogService ForSource(string source) => this;
            public bool IsEnabled(LogLevel level) => true;
            public void Log(LogLevel level, string message) { }
            public void Log(LogLevel level, string message, Exception exception) { }
        }
    }
}
