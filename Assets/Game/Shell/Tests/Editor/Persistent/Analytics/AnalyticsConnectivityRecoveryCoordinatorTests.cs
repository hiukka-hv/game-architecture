using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Game.Persistent;
using Game.Persistent.Network;
using NUnit.Framework;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Events;
using UnityArchitect.Systems.Analytics;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.Network;
using UnityArchitect.Systems.RemoteConfig;
using Object = UnityEngine.Object;

namespace Game.Tests.Persistent.Analytics
{
    public sealed class AnalyticsConnectivityRecoveryCoordinatorTests
    {
        [Test]
        public async Task Connectivity_WhenStartupNotAttempted_DoesNotRefresh()
        {
            var harness = new Harness();

            try
            {
                await harness.InitializeAsync();
                harness.Connectivity.Publish(Online());
                await Task.Yield();

                Assert.That(harness.RemoteConfig.RefreshCount, Is.Zero);
            }
            finally
            {
                await harness.ShutdownAsync();
            }
        }

        [Test]
        public async Task Connectivity_WhenOnlineReturns_RecoversInOrder()
        {
            var operations = new List<string>();
            var harness = new Harness(operations);

            try
            {
                await harness.InitializeAsync();
                operations.Clear();
                harness.Analytics.Publish(
                    AnalyticsServiceState.Degraded);
                harness.Connectivity.Publish(Online());
                await WaitUntilAsync(
                    () => harness.Analytics.FlushCount == 1);

                Assert.That(
                    operations,
                    Is.EqualTo(new[]
                    {
                        "refresh",
                        "collection:true",
                        "initialize",
                        "flush"
                    }));
            }
            finally
            {
                await harness.ShutdownAsync();
            }
        }

        [Test]
        public async Task Connectivity_WhenCheckingRepeats_DoesNotRecoverTwice()
        {
            var harness = new Harness();

            try
            {
                await harness.InitializeAsync();
                harness.Analytics.Publish(AnalyticsServiceState.Ready);
                harness.Connectivity.Publish(Online());
                await WaitUntilAsync(
                    () => harness.Analytics.FlushCount == 1);

                harness.Connectivity.Publish(Checking());
                harness.Connectivity.Publish(Online());
                await Task.Yield();

                Assert.That(harness.RemoteConfig.RefreshCount, Is.EqualTo(1));
                Assert.That(harness.Analytics.FlushCount, Is.EqualTo(1));
            }
            finally
            {
                await harness.ShutdownAsync();
            }
        }

        [Test]
        public async Task Refresh_WhenProviderFails_RetainsActivePolicy()
        {
            var harness = new Harness();
            harness.RemoteConfig.RefreshHandler = cancellationToken =>
                Task.FromException(
                    new InvalidOperationException("offline"));

            try
            {
                await harness.InitializeAsync();
                harness.Analytics.Publish(
                    AnalyticsServiceState.Degraded);
                harness.Connectivity.Publish(Online());
                await WaitUntilAsync(
                    () => harness.Analytics.FlushCount == 1);

                Assert.That(
                    harness.Analytics.CollectionValues.Last(),
                    Is.True);
                Assert.That(harness.Analytics.InitializeCount, Is.EqualTo(1));
                Assert.That(harness.Logging.WarningCount, Is.EqualTo(1));
            }
            finally
            {
                await harness.ShutdownAsync();
            }
        }

        [Test]
        public async Task Shutdown_WhenRecoveryIsActive_CancelsAndUnsubscribes()
        {
            var refreshStarted = new TaskCompletionSource<bool>(
                TaskCreationOptions.RunContinuationsAsynchronously);
            var harness = new Harness();
            harness.RemoteConfig.RefreshHandler = cancellationToken =>
            {
                refreshStarted.TrySetResult(true);
                var completion = new TaskCompletionSource<bool>(
                    TaskCreationOptions.RunContinuationsAsynchronously);
                cancellationToken.Register(
                    () => completion.TrySetCanceled(cancellationToken));
                return completion.Task;
            };

            await harness.InitializeAsync();
            harness.Analytics.Publish(AnalyticsServiceState.Ready);
            harness.Connectivity.Publish(Online());
            await refreshStarted.Task;
            await harness.ShutdownAsync();
            int refreshCount = harness.RemoteConfig.RefreshCount;

            harness.Connectivity.Publish(Offline());
            harness.Connectivity.Publish(Online());
            await Task.Yield();

            Assert.That(
                harness.RemoteConfig.RefreshCount,
                Is.EqualTo(refreshCount));
        }

        private static async Task WaitUntilAsync(Func<bool> condition)
        {
            for (int attempt = 0; attempt < 200; attempt++)
            {
                if (condition())
                {
                    return;
                }

                await Task.Delay(1);
            }

            throw new TimeoutException(
                "The asynchronous recovery condition was not reached.");
        }

        private static ConnectivitySnapshot Offline()
        {
            return new ConnectivitySnapshot(
                ConnectivityState.InternetUnreachable,
                NetworkConnectionType.LocalAreaNetwork);
        }

        private static ConnectivitySnapshot Online()
        {
            return new ConnectivitySnapshot(
                ConnectivityState.Online,
                NetworkConnectionType.LocalAreaNetwork,
                204L);
        }

        private static ConnectivitySnapshot Checking()
        {
            return new ConnectivitySnapshot(
                ConnectivityState.Checking,
                NetworkConnectionType.LocalAreaNetwork);
        }

        private sealed class Harness
        {
            private readonly BoolVariable _operationalPolicy;
            private readonly AnalyticsCollectionPolicyCoordinator _policy;
            private readonly AnalyticsConnectivityRecoveryCoordinator
                _recovery;
            private bool _shutdown;

            public FakeAnalyticsService Analytics { get; }
            public FakeRemoteConfigService RemoteConfig { get; }
            public FakeConnectivityGate Connectivity { get; }
            public FakeLogService Logging { get; }

            public Harness(List<string> operations = null)
            {
                _operationalPolicy =
                    ScriptableObject.CreateInstance<BoolVariable>();
                _operationalPolicy.SetValue(true);
                Analytics = new FakeAnalyticsService(operations);
                RemoteConfig = new FakeRemoteConfigService(operations);
                Connectivity = new FakeConnectivityGate(Offline());
                Logging = new FakeLogService();
                _policy = new AnalyticsCollectionPolicyCoordinator(
                    true,
                    _operationalPolicy,
                    null,
                    null,
                    Analytics,
                    Logging);
                _recovery =
                    new AnalyticsConnectivityRecoveryCoordinator(
                        _policy,
                        Analytics,
                        RemoteConfig,
                        Connectivity,
                        Logging);
            }

            public async Task InitializeAsync()
            {
                await _policy.InitializeAsync();
                await _recovery.InitializeAsync();
            }

            public async Task ShutdownAsync()
            {
                if (_shutdown)
                {
                    return;
                }

                _shutdown = true;
                await _recovery.ShutdownAsync();
                await _policy.ShutdownAsync();
                Object.DestroyImmediate(_operationalPolicy);
            }
        }

        private sealed class FakeAnalyticsService : IAnalyticsService
        {
            private readonly List<string> _operations;

            public List<bool> CollectionValues { get; } =
                new List<bool>();

            public int InitializeCount { get; private set; }
            public int FlushCount { get; private set; }

            public AnalyticsServiceSnapshot Current { get; private set; } =
                Snapshot(AnalyticsServiceState.Uninitialized);

            public event Action<AnalyticsServiceSnapshot> Changed;

            public FakeAnalyticsService(List<string> operations)
            {
                _operations = operations;
            }

            public Task InitializeAsync(
                CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                InitializeCount++;
                _operations?.Add("initialize");
                Publish(AnalyticsServiceState.Ready);
                return Task.CompletedTask;
            }

            public AnalyticsTrackResult Track(
                string eventName,
                IReadOnlyDictionary<string, AnalyticsValue> properties = null)
            {
                return new AnalyticsTrackResult(
                    AnalyticsTrackStatus.Accepted,
                    0);
            }

            public AnalyticsTrackResult Track(AnalyticsEventRequest request)
            {
                return new AnalyticsTrackResult(
                    AnalyticsTrackStatus.Accepted,
                    0);
            }

            public void SetDefaultProperties(
                IReadOnlyDictionary<string, AnalyticsValue> properties)
            {
            }

            public void SetUserProperty(string name, AnalyticsValue value)
            {
            }

            public void ClearUserProperty(string name)
            {
            }

            public void SetUserProperties(
                IReadOnlyList<AnalyticsUserProperty> properties)
            {
            }

            public Task SetCollectionEnabledAsync(
                bool enabled,
                CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                CollectionValues.Add(enabled);
                _operations?.Add(
                    $"collection:{enabled.ToString().ToLowerInvariant()}");
                return Task.CompletedTask;
            }

            public Task FlushAsync(
                CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                FlushCount++;
                _operations?.Add("flush");
                return Task.CompletedTask;
            }

            public void Publish(AnalyticsServiceState state)
            {
                Current = Snapshot(state);
                Changed?.Invoke(Current);
            }

            private static AnalyticsServiceSnapshot Snapshot(
                AnalyticsServiceState state)
            {
                return new AnalyticsServiceSnapshot(
                    state,
                    state != AnalyticsServiceState.Uninitialized,
                    true,
                    false,
                    0,
                    0,
                    0L,
                    0L);
            }
        }

        private sealed class FakeRemoteConfigService : IRemoteConfigService
        {
            private readonly List<string> _operations;

            public Func<CancellationToken, Task> RefreshHandler { get; set; }

            public int RefreshCount { get; private set; }
            public RemoteConfigSnapshot Current => null;
            public bool HasRemoteSource => true;
            public string LastError { get; set; } = string.Empty;

            public event Action<RemoteConfigSnapshot> Changed
            {
                add
                {
                }
                remove
                {
                }
            }

            public FakeRemoteConfigService(List<string> operations)
            {
                _operations = operations;
            }

            public async Task<RemoteConfigSnapshot> RefreshAsync(
                CancellationToken cancellationToken = default)
            {
                RefreshCount++;
                _operations?.Add("refresh");

                if (RefreshHandler != null)
                {
                    await RefreshHandler(cancellationToken);
                }

                return Current;
            }
        }

        private sealed class FakeConnectivityGate : IConnectivityGate
        {
            public ConnectivitySnapshot Current { get; private set; }

            public event Action<ConnectivitySnapshot> Changed;

            public FakeConnectivityGate(ConnectivitySnapshot current)
            {
                Current = current;
            }

            public IConnectivityGate.AccessResult Evaluate(
                ConnectivityAccessPolicy policy,
                ConnectivitySnapshot snapshot)
            {
                return new IConnectivityGate.AccessResult(
                    snapshot.IsOnline
                        ? IConnectivityGate.AccessDecision.Allowed
                        : IConnectivityGate.AccessDecision.Degraded,
                    snapshot);
            }

            public Task<IConnectivityGate.AccessResult> EvaluateAsync(
                ConnectivityAccessPolicy policy,
                CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                return Task.FromResult(Evaluate(policy, Current));
            }

            public void Publish(ConnectivitySnapshot snapshot)
            {
                Current = snapshot;
                Changed?.Invoke(snapshot);
            }
        }

        private sealed class FakeLogService : ILogService
        {
            public int WarningCount { get; private set; }

            public ILogService ForSource(string source)
            {
                return this;
            }

            public bool IsEnabled(LogLevel level)
            {
                return true;
            }

            public void Log(LogLevel level, string message)
            {
                if (level == LogLevel.Warning)
                {
                    WarningCount++;
                }
            }

            public void Log(
                LogLevel level,
                string message,
                Exception exception)
            {
                Log(level, message);
            }
        }
    }
}
