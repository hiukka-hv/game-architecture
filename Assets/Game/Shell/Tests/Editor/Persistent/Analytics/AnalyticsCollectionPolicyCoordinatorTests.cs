using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Game.Persistent;
using Game.Persistent.Analytics.Consent;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Events;
using UnityArchitect.Platforms.Unity.Privacy;
using UnityArchitect.Platforms.Unity.RemoteConfig;
using UnityArchitect.Systems.Analytics;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.Privacy;
using UnityArchitect.Systems.RemoteConfig;
using Object = UnityEngine.Object;
using UnityScene = UnityEngine.SceneManagement.Scene;

namespace Game.Tests.Persistent.Analytics
{
    public sealed class AnalyticsCollectionPolicyCoordinatorTests
    {
        private const string PersistentScenePath =
            "Assets/Game/Shell/Persistent/Scenes/Persistent.unity";

        private const string RemoteConfigPath =
            "Assets/Game/Shell/Persistent/Configs/Services/RemoteConfig/" +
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
        public async Task Initialize_WhenOperationalPolicyExists_AppliesPolicy()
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
            }
            finally
            {
                await coordinator.ShutdownAsync();
            }
        }

        [Test]
        public async Task Initialize_WhenLocalCollectionDisabled_OthersCannotEnable()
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
        public async Task Privacy_WhenPurposeIsNotCollectable_FailsClosed()
        {
            var privacy = new FakePrivacyConsentService(false);
            var analytics = new FakeAnalyticsService();
            AnalyticsCollectionPolicyCoordinator coordinator = Create(
                privacy: privacy,
                analytics: analytics);

            try
            {
                await coordinator.InitializeAsync();

                Assert.That(
                    analytics.CollectionValues,
                    Is.EqualTo(new[] { false }));
                Assert.That(
                    privacy.LastPurposeId,
                    Is.EqualTo("analytics"));
            }
            finally
            {
                await coordinator.ShutdownAsync();
            }
        }

        [Test]
        public async Task Privacy_WhenDecisionChanges_ReappliesConjunction()
        {
            var privacy = new FakePrivacyConsentService(false);
            var analytics = new FakeAnalyticsService();
            AnalyticsCollectionPolicyCoordinator coordinator = Create(
                privacy: privacy,
                analytics: analytics);

            try
            {
                await coordinator.InitializeAsync();
                privacy.Publish(true);
                await WaitUntilAsync(
                    () => analytics.CollectionValues.Count == 2);

                Assert.That(
                    analytics.CollectionValues,
                    Is.EqualTo(new[] { false, true }));
            }
            finally
            {
                await coordinator.ShutdownAsync();
            }
        }

        [Test]
        public async Task Shutdown_WhenPoliciesChange_DoesNotApplyAgain()
        {
            var privacy = new FakePrivacyConsentService(false);
            var analytics = new FakeAnalyticsService();
            AnalyticsCollectionPolicyCoordinator coordinator = Create(
                privacy: privacy,
                analytics: analytics);

            await coordinator.InitializeAsync();
            await coordinator.ShutdownAsync();
            int applyCount = analytics.CollectionValues.Count;

            privacy.Publish(true);
            _operationalCollectionEnabled.SetValue(false);
            await Task.Yield();

            Assert.That(
                analytics.CollectionValues.Count,
                Is.EqualTo(applyCount));
        }

        [Test]
        public void PersistentScene_WhenImported_WiresOperationalAndPrivacyPolicy()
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
                SerializedProperty privacyPurpose =
                    serialized.FindProperty("privacyPurpose");
                var catalog = privacyPurpose
                    .FindPropertyRelative("catalog")
                    .objectReferenceValue as PrivacyConsentCatalog;
                string purposeId = privacyPurpose
                    .FindPropertyRelative("purposeId")
                    .stringValue;
                var consentConfig = serialized
                    .FindProperty("consentPresentationConfig")
                    .objectReferenceValue as
                    AnalyticsConsentPresentationConfig;
                RemoteConfigConfig remoteConfig =
                    AssetDatabase.LoadAssetAtPath<RemoteConfigConfig>(
                        RemoteConfigPath);
                RemoteConfigEntry entry = remoteConfig.Entries.Single(
                    candidate => string.Equals(
                        candidate.Key,
                        "analytics_collection_enabled",
                        StringComparison.Ordinal));

                Assert.That(variable, Is.Not.Null);
                Assert.That(
                    variable.name,
                    Is.EqualTo("AnalyticsOperationalCollectionEnabled"));
                Assert.That(catalog, Is.Not.Null);
                Assert.That(catalog.Contains(purposeId), Is.True);
                Assert.That(purposeId, Is.EqualTo("analytics"));
                Assert.That(consentConfig, Is.Not.Null);
                Assert.DoesNotThrow(consentConfig.Validate);
                Assert.That(entry.Type, Is.EqualTo(
                    RemoteConfigValueType.Boolean));
                Assert.That(entry.WritesToVariable, Is.True);
                Assert.That(entry.OutputVariable, Is.SameAs(variable));
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        private AnalyticsCollectionPolicyCoordinator Create(
            bool localCollectionEnabled = true,
            FakePrivacyConsentService privacy = null,
            FakeAnalyticsService analytics = null)
        {
            return new AnalyticsCollectionPolicyCoordinator(
                localCollectionEnabled,
                _operationalCollectionEnabled,
                privacy,
                privacy == null ? null : "analytics",
                analytics ?? new FakeAnalyticsService(),
                new FakeLogService());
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
                "The asynchronous policy condition was not reached.");
        }

        private sealed class FakeAnalyticsService : IAnalyticsService
        {
            public List<bool> CollectionValues { get; } =
                new List<bool>();

            public AnalyticsServiceSnapshot Current { get; private set; }

            public event Action<AnalyticsServiceSnapshot> Changed
            {
                add
                {
                }
                remove
                {
                }
            }

            public Task InitializeAsync(
                CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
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
                return Task.CompletedTask;
            }

            public Task FlushAsync(
                CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                return Task.CompletedTask;
            }
        }

        private sealed class FakePrivacyConsentService :
            IPrivacyConsentService
        {
            private bool _canCollect;

            public string LastPurposeId { get; private set; }

            public PrivacyConsentServiceSnapshot Current { get; private set; }

            public event Action<PrivacyConsentServiceSnapshot> Changed;

            public FakePrivacyConsentService(bool canCollect)
            {
                _canCollect = canCollect;
                Current = Snapshot();
            }

            public Task InitializeAsync(
                CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                return Task.CompletedTask;
            }

            public Task RefreshAsync(
                CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                return Task.CompletedTask;
            }

            public Task RequestConsentAsync(
                CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                return Task.CompletedTask;
            }

            public Task ShowPrivacyOptionsAsync(
                CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                return Task.CompletedTask;
            }

            public bool CanCollect(string purposeId)
            {
                LastPurposeId = purposeId;
                return _canCollect;
            }

            public void Publish(bool canCollect)
            {
                _canCollect = canCollect;
                Current = Snapshot();
                Changed?.Invoke(Current);
            }

            private PrivacyConsentServiceSnapshot Snapshot()
            {
                return new PrivacyConsentServiceSnapshot(
                    _canCollect
                        ? PrivacyConsentServiceState.Ready
                        : PrivacyConsentServiceState.Degraded,
                    Array.Empty<PrivacyConsentRecord>());
            }
        }

        private sealed class FakeLogService : ILogService
        {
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
            }

            public void Log(
                LogLevel level,
                string message,
                Exception exception)
            {
            }
        }
    }
}
