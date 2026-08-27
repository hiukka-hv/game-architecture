using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Game.Persistent;
using Game.Persistent.Network;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Events;
using UnityArchitect.Platforms.Unity.RemoteConfig;
using UnityArchitect.Systems.Analytics;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.Network;
using UnityArchitect.Systems.RemoteConfig;
using Object = UnityEngine.Object;
using UnityScene = UnityEngine.SceneManagement.Scene;

namespace Game.Tests.Persistent.Analytics
{
    public sealed class AnalyticsCollectionPolicyCoordinatorTests
    {
        private const string PersistentScenePath =
            "Assets/Game/Scenes/Application/Persistent.unity";

        private const string RemoteConfigPath =
            "Assets/Game/Configs/Services/RemoteConfig/" +
            "RemoteConfigDefaults.asset";

        private BoolVariable _operationalCollectionEnabled;

        [SetUp]
        public void SetUp()
        {
            _operationalCollectionEnabled =
                ScriptableObject.CreateInstance<BoolVariable>();
            _operationalCollectionEnabled.SetValue(true);
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_operationalCollectionEnabled);
        }

        [Test]
        public async Task Initialize_WhenOperationalPolicyExists_AppliesBeforeStartup()
        {
            var analytics = new FakeAnalyticsService();
            AnalyticsCollectionPolicyCoordinator coordinator = Create(
                analytics: analytics);

            try
            {
                await coordinator.InitializeAsync();

                Assert.That(
                    analytics.CollectionValues,
                    Is.EqualTo(new[] { true }));
                Assert.That(analytics.InitializeCount, Is.Zero);
            }
            finally
            {
                await coordinator.ShutdownAsync();
            }
        }

        [Test]
        public async Task Initialize_WhenLocalCollectionDisabled_RemoteCannotEnable()
        {
            var analytics = new FakeAnalyticsService();
            AnalyticsCollectionPolicyCoordinator coordinator = Create(
                localCollectionEnabled: false,
                analytics: analytics);

            try
            {
                await coordinator.InitializeAsync();

                Assert.That(
                    analytics.CollectionValues,
                    Is.EqualTo(new[] { false }));
            }
            finally
            {
                await coordinator.ShutdownAsync();
            }
        }

        [Test]
        public async Task OperationalPolicy_WhenValueChanges_UpdatesAnalytics()
        {
            var analytics = new FakeAnalyticsService();
            AnalyticsCollectionPolicyCoordinator coordinator = Create(
                analytics: analytics);

            try
            {
                await coordinator.InitializeAsync();

                _operationalCollectionEnabled.SetValue(false);
                await WaitUntilAsync(
                    () => analytics.CollectionValues.Count == 2);

                Assert.That(
                    analytics.CollectionValues,
                    Is.EqualTo(new[] { true, false }));
            }
            finally
            {
                await coordinator.ShutdownAsync();
            }
        }

        [Test]
        public async Task Connectivity_WhenStartupNotAttempted_DoesNotRefresh()
        {
            var connectivity = new FakeConnectivityGate(Offline());
            var remoteConfig = new FakeRemoteConfigService();
            AnalyticsCollectionPolicyCoordinator coordinator = Create(
                remoteConfig: remoteConfig,
                connectivity: connectivity);

            try
            {
                await coordinator.InitializeAsync();

                connectivity.Publish(Online());
                await Task.Yield();

                Assert.That(remoteConfig.RefreshCount, Is.Zero);
            }
            finally
            {
                await coordinator.ShutdownAsync();
            }
        }

        [Test]
        public async Task Connectivity_WhenOnlineReturns_RefreshesThenRecoversAnalytics()
        {
            var operations = new List<string>();
            var connectivity = new FakeConnectivityGate(Offline());
            var remoteConfig = new FakeRemoteConfigService
            {
                RefreshHandler = cancellationToken =>
                {
                    operations.Add("refresh");
                    return Task.CompletedTask;
                }
            };
            var analytics = new FakeAnalyticsService(operations);
            AnalyticsCollectionPolicyCoordinator coordinator = Create(
                analytics: analytics,
                remoteConfig: remoteConfig,
                connectivity: connectivity);

            try
            {
                await coordinator.InitializeAsync();
                operations.Clear();
                analytics.Publish(AnalyticsServiceState.Degraded);

                connectivity.Publish(Online());
                await WaitUntilAsync(() => analytics.FlushCount == 1);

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
                await coordinator.ShutdownAsync();
            }
        }

        [Test]
        public async Task Connectivity_WhenProbeChecksAgain_DoesNotDuplicateRecovery()
        {
            var connectivity = new FakeConnectivityGate(Offline());
            var remoteConfig = new FakeRemoteConfigService();
            var analytics = new FakeAnalyticsService();
            AnalyticsCollectionPolicyCoordinator coordinator = Create(
                analytics: analytics,
                remoteConfig: remoteConfig,
                connectivity: connectivity);

            try
            {
                await coordinator.InitializeAsync();
                analytics.Publish(AnalyticsServiceState.Ready);
                connectivity.Publish(Online());
                await WaitUntilAsync(() => analytics.FlushCount == 1);

                connectivity.Publish(Checking());
                connectivity.Publish(Online());
                await Task.Yield();

                Assert.That(remoteConfig.RefreshCount, Is.EqualTo(1));
                Assert.That(analytics.FlushCount, Is.EqualTo(1));
            }
            finally
            {
                await coordinator.ShutdownAsync();
            }
        }

        [Test]
        public async Task Refresh_WhenProviderFails_RetainsPolicyAndRecoversAnalytics()
        {
            var connectivity = new FakeConnectivityGate(Offline());
            var remoteConfig = new FakeRemoteConfigService
            {
                RefreshHandler = cancellationToken =>
                    Task.FromException(
                        new InvalidOperationException("offline"))
            };
            var analytics = new FakeAnalyticsService();
            var logging = new FakeLogService();
            AnalyticsCollectionPolicyCoordinator coordinator = Create(
                analytics: analytics,
                remoteConfig: remoteConfig,
                connectivity: connectivity,
                logging: logging);

            try
            {
                await coordinator.InitializeAsync();
                analytics.Publish(AnalyticsServiceState.Degraded);

                connectivity.Publish(Online());
                await WaitUntilAsync(() => analytics.FlushCount == 1);

                Assert.That(
                    analytics.CollectionValues.Last(),
                    Is.True);
                Assert.That(analytics.InitializeCount, Is.EqualTo(1));
                Assert.That(logging.WarningCount, Is.EqualTo(1));
            }
            finally
            {
                await coordinator.ShutdownAsync();
            }
        }

        [Test]
        public async Task Shutdown_WhenRecoveryIsActive_CancelsAndUnsubscribes()
        {
            var connectivity = new FakeConnectivityGate(Offline());
            var refreshStarted = new TaskCompletionSource<bool>(
                TaskCreationOptions.RunContinuationsAsynchronously);
            var remoteConfig = new FakeRemoteConfigService
            {
                RefreshHandler = cancellationToken =>
                {
                    refreshStarted.TrySetResult(true);
                    var completion = new TaskCompletionSource<bool>(
                        TaskCreationOptions.RunContinuationsAsynchronously);
                    cancellationToken.Register(
                        () => completion.TrySetCanceled(cancellationToken));
                    return completion.Task;
                }
            };
            var analytics = new FakeAnalyticsService();
            AnalyticsCollectionPolicyCoordinator coordinator = Create(
                analytics: analytics,
                remoteConfig: remoteConfig,
                connectivity: connectivity);

            await coordinator.InitializeAsync();
            analytics.Publish(AnalyticsServiceState.Ready);
            connectivity.Publish(Online());
            await refreshStarted.Task;

            await coordinator.ShutdownAsync();
            int refreshCount = remoteConfig.RefreshCount;
            connectivity.Publish(Offline());
            connectivity.Publish(Online());
            _operationalCollectionEnabled.SetValue(false);
            await Task.Yield();

            Assert.That(remoteConfig.RefreshCount, Is.EqualTo(refreshCount));
            Assert.That(
                analytics.CollectionValues.Last(),
                Is.True);
        }

        [Test]
        public void PersistentScene_WhenImported_WiresOperationalPolicy()
        {
            UnityScene scene =
                EditorSceneManager.OpenPreviewScene(PersistentScenePath);

            try
            {
                AnalyticsServiceInstaller installer = scene
                    .GetRootGameObjects()
                    .SelectMany(root => root.GetComponentsInChildren<
                        AnalyticsServiceInstaller>(true))
                    .Single();
                SerializedObject serialized = new SerializedObject(installer);
                Object variable = serialized
                    .FindProperty("operationalCollectionEnabled")
                    .objectReferenceValue;
                RemoteConfigConfig remoteConfig =
                    AssetDatabase.LoadAssetAtPath<RemoteConfigConfig>(
                        RemoteConfigPath);
                RemoteConfigEntry entry = remoteConfig.Entries.Single(
                    candidate => string.Equals(
                        candidate.Key,
                        "analytics_collection_enabled",
                        StringComparison.Ordinal));

                Assert.That(variable, Is.Not.Null);
                Assert.That(variable.name, Is.EqualTo(
                    "AnalyticsOperationalCollectionEnabled"));
                Assert.That(entry.Type, Is.EqualTo(
                    RemoteConfigValueType.Boolean));
                Assert.That(entry.WritesToVariable, Is.True);
                Assert.That(entry.OutputVariable, Is.SameAs(variable));
                Assert.That(
                    entry.CreateDefaultValue().GetBoolean(entry.Key),
                    Is.True);
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        private AnalyticsCollectionPolicyCoordinator Create(
            bool localCollectionEnabled = true,
            FakeAnalyticsService analytics = null,
            FakeRemoteConfigService remoteConfig = null,
            FakeConnectivityGate connectivity = null,
            FakeLogService logging = null)
        {
            return new AnalyticsCollectionPolicyCoordinator(
                localCollectionEnabled,
                _operationalCollectionEnabled,
                analytics ?? new FakeAnalyticsService(),
                remoteConfig ?? new FakeRemoteConfigService(),
                connectivity ?? new FakeConnectivityGate(Offline()),
                logging ?? new FakeLogService());
        }

        private static async Task WaitUntilAsync(
            Func<bool> condition)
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
                "The asynchronous integration condition was not reached.");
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

            public FakeAnalyticsService(List<string> operations = null)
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

            public void SetUserProperty(
                string name,
                AnalyticsValue value)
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
                _operations?.Add($"collection:{enabled.ToString().ToLowerInvariant()}");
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
            public Func<CancellationToken, Task> RefreshHandler { get; set; }

            public int RefreshCount { get; private set; }
            public RemoteConfigSnapshot Current => null;
            public bool HasRemoteSource => true;
            public string LastError { get; set; } = string.Empty;

            public event Action<RemoteConfigSnapshot> Changed;

            public async Task<RemoteConfigSnapshot> RefreshAsync(
                CancellationToken cancellationToken = default)
            {
                RefreshCount++;
                if (RefreshHandler != null)
                {
                    await RefreshHandler(cancellationToken);
                }

                Changed?.Invoke(Current);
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
