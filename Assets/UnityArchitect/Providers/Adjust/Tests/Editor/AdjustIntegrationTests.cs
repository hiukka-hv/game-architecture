using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityArchitect.Systems.Advertising;
using UnityArchitect.Systems.IAP;

namespace UnityArchitect.Platforms.Unity.Adjust.Tests
{
    [TestFixture]
    public sealed class AdjustIntegrationTests
    {
        private AdjustConfig _settings;
        private FakeAdjustSdk _sdk;
        private AdjustRuntime _runtime;
        private List<string> _warnings;

        [SetUp]
        public void SetUp()
        {
            _settings = AdjustConfig.Create("purchase", ("level_end", "lvlend"));
            _sdk = new FakeAdjustSdk();
            _runtime = new AdjustRuntime(_settings, _sdk);
            _warnings = new List<string>();
        }

        [TearDown]
        public void TearDown() => UnityEngine.Object.DestroyImmediate(_settings);

        [Test]
        public void Runtime_StartsOnlyOnceCollectionIsAllowed_AndDisablesWhenItStops()
        {
            _runtime.SetCollectionEnabled(false);
            Assert.That(_sdk.Starts, Is.Zero);

            _runtime.SetCollectionEnabled(true);
            _runtime.SetCollectionEnabled(true);
            _runtime.SetCollectionEnabled(false);

            Assert.That(_sdk.Starts, Is.EqualTo(1));
            Assert.That(_sdk.EnabledStates, Is.EqualTo(new[] { false }));
            Assert.That(_runtime.IsTracking, Is.False);
        }

        [Test]
        public void MappedEvents_SendOnlyListedEvents_AndNothingWhileCollectionIsOff()
        {
            _runtime.SetCollectionEnabled(true);

            Assert.That(_runtime.TrackMappedEvent("level_end"), Is.True);
            Assert.That(_runtime.TrackMappedEvent("level_start"), Is.False);
            _runtime.SetCollectionEnabled(false);
            Assert.That(_runtime.TrackMappedEvent("level_end"), Is.False);

            Assert.That(_sdk.Events.ConvertAll(e => e.Token), Is.EqualTo(new[] { "lvlend" }));
        }

        [Test]
        public void GlobalParametersAndPushToken_SetBeforeTheStart_AreAppliedWhenAdjustStarts()
        {
            _runtime.SetGlobalCallbackParameter("player", "p1");
            _runtime.SetGlobalPartnerParameter("cohort", "a");
            _runtime.SetGlobalPartnerParameter("removed", "x");
            _runtime.RemoveGlobalPartnerParameter("removed");
            _runtime.SetPushToken("push");
            Assert.That(_sdk.Calls, Is.Empty);

            _runtime.SetCollectionEnabled(true);

            Assert.That(_sdk.Calls, Is.EqualTo(new[] { "callback:player=p1", "partner:cohort=a", "push:push" }));
        }

        [Test]
        public void ConsentCalls_AreSkippedWhileOff_AndForgetMeNeedsAStartedAdjust()
        {
            Assert.That(_runtime.TrackMeasurementConsent(true), Is.False);
            Assert.Throws<InvalidOperationException>(_runtime.GdprForgetMe);

            _runtime.SetCollectionEnabled(true);
            var sharing = new AdjustThirdPartySharingRequest(false);
            sharing.GranularOptions.Add(("google_dma", "eea", "1"));

            Assert.That(_runtime.TrackMeasurementConsent(true), Is.True);
            Assert.That(_runtime.TrackThirdPartySharing(sharing), Is.True);
            _runtime.GdprForgetMe();
            Assert.That(_sdk.Calls, Is.EqualTo(new[] { "consent:True", "sharing:False:1", "forget" }));
        }

        [Test]
        public void AdRevenue_UsesTheProvidersSourceAndSkipsAnUnknownProvider()
        {
            _runtime.SetCollectionEnabled(true);
            AdjustAdRevenueTracker.Track(_runtime, Revenue("applovin_max"), _warnings.Add);
            AdjustAdRevenueTracker.Track(_runtime, Revenue("other"), _warnings.Add);

            Assert.That(_sdk.AdRevenue, Is.EqualTo(new[] { "applovin_max_sdk:0.02:USD:AppLovin:interstitial" }));
            Assert.That(_warnings, Has.Count.EqualTo(1));
        }

        [Test]
        public void AdRevenue_FromMax_FindsTheSourceUnderTheOldMaxKeyToo()
        {
            var settings = AdjustConfig.Create();
            try
            {
                var serialized = new UnityEditor.SerializedObject(settings);
                serialized.FindProperty("adRevenueSources").GetArrayElementAtIndex(0)
                    .FindPropertyRelative("providerKey").stringValue = "max";
                serialized.ApplyModifiedPropertiesWithoutUndo();

                Assert.That(settings.AdRevenueSourceOf(AdjustConfig.MaxProviderKey), Is.EqualTo("applovin_max_sdk"));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(settings);
            }
        }

        [Test]
        public async Task PurchaseReporter_SendsRevenueWithTheTransactionId()
        {
            _runtime.SetCollectionEnabled(true);
            var reporter = new AdjustPurchaseReporter(_runtime, _warnings.Add);

            IAPPurchaseReportOutcome outcome = await reporter.ReportAsync(Report(1.99d), CancellationToken.None);

            Assert.That(outcome, Is.EqualTo(IAPPurchaseReportOutcome.Sent));
            AdjustEventRequest sent = _sdk.Events[0];
            Assert.That(sent.ProductId, Is.EqualTo("coins"));
            Assert.That(sent.Token, Is.EqualTo("purchase"));
            Assert.That(sent.Revenue, Is.EqualTo(1.99d));
            Assert.That(sent.Currency, Is.EqualTo("USD"));
            Assert.That(sent.TransactionId, Is.EqualTo("txn"));
            Assert.That(sent.DeduplicationId, Is.EqualTo("txn"));
        }

        [Test]
        public async Task PurchaseReporter_WaitsBeforeTheStart_DropsWhenOffOrUnpriced()
        {
            var reporter = new AdjustPurchaseReporter(_runtime, _warnings.Add);
            Assert.That(await reporter.ReportAsync(Report(1d), CancellationToken.None),
                Is.EqualTo(IAPPurchaseReportOutcome.RetryLater));

            _runtime.SetCollectionEnabled(true);
            Assert.That(await reporter.ReportAsync(Report(0d), CancellationToken.None),
                Is.EqualTo(IAPPurchaseReportOutcome.Discard));
            _runtime.SetCollectionEnabled(false);
            Assert.That(await reporter.ReportAsync(Report(1d), CancellationToken.None),
                Is.EqualTo(IAPPurchaseReportOutcome.Discard));

            Assert.That(_sdk.Events, Is.Empty);
            Assert.That(_warnings, Has.Count.EqualTo(1));
        }

        [Test]
        public void EmptyAppToken_PassesValidation_AndKeepsAdjustOff()
        {
            var settings = AdjustConfig.Create(string.Empty, string.Empty, null);
            try
            {
                settings.Validate();
                var runtime = new AdjustRuntime(settings, _sdk);

                UnityEngine.TestTools.LogAssert.Expect(LogType.Warning,
                    new System.Text.RegularExpressions.Regex("no Adjust app token"));
                runtime.SetCollectionEnabled(true);
                runtime.SetCollectionEnabled(true);

                Assert.That(_sdk.Starts, Is.Zero);
                Assert.That(runtime.IsStarted, Is.False);
                Assert.That(runtime.TrackMappedEvent("level_end"), Is.False);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(settings);
            }
        }

        [Test]
        public void AppTokenWithSpaces_FailsValidation()
        {
            var settings = AdjustConfig.Create(" token", "iostoken", null);
            try
            {
                Assert.Throws<InvalidOperationException>(settings.Validate);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(settings);
            }
        }

        [Test]
        public void Settings_RejectVerboseLoggingInProduction()
        {
            var settings = AdjustConfig.Create();
            try
            {
                var serialized = new UnityEditor.SerializedObject(settings);
                serialized.FindProperty("environment").enumValueIndex = (int)AdjustBuildEnvironment.Production;
                serialized.FindProperty("logLevel").enumValueIndex = (int)AdjustSdkLogLevel.Verbose;
                serialized.ApplyModifiedPropertiesWithoutUndo();

                Assert.Throws<InvalidOperationException>(settings.Validate);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(settings);
            }
        }

        [Test]
        public void Start_AsksForTheAdjustIdAtOnce()
        {
            Assert.That(_sdk.AdidRequests, Is.Zero);

            _runtime.SetCollectionEnabled(true);

            Assert.That(_sdk.AdidRequests, Is.EqualTo(1));
        }

        [Test]
        public async Task Adid_IsAskedOnceAndShared()
        {
            _runtime.SetCollectionEnabled(true);

            Task<string> first = _runtime.GetAdidAsync();
            Task<string> second = _runtime.GetAdidAsync();
            _sdk.CompleteAdid("adid-1");

            Assert.That(await first, Is.EqualTo("adid-1"));
            Assert.That(await second, Is.EqualTo("adid-1"));
            Assert.That(_sdk.AdidRequests, Is.EqualTo(1));
        }

        [Test]
        public async Task DeviceIds_AddAdjustIds_AndLeaveALateOneEmpty()
        {
            var device = new FixedDeviceIds();
            var source = new AdjustIAPDeviceIdSource(_runtime, device, TimeSpan.FromMilliseconds(50));

            IAPDeviceIds beforeStart = await source.GetAsync(CancellationToken.None);
            _runtime.SetCollectionEnabled(true);
            IAPDeviceIds started = await source.GetAsync(CancellationToken.None);

            Assert.That(beforeStart.AttributionId, Is.Empty);
            Assert.That(beforeStart.DeviceId, Is.EqualTo("dev"));
            Assert.That(started.AttributionId, Is.Empty, "The Adjust id never came, so it waits only the timeout.");
            Assert.That(started.AdvertisingId, Is.EqualTo("gaid"));
            Assert.That(started.VendorId, Is.EqualTo("vendor"));
        }

        [Test]
        public void Runtimes_UseTheInstallersRuntime_OrOneSharedPerSettings()
        {
            AdjustRuntime registered =
                AdjustRuntimes.Resolve(new Services(_runtime), null, "test", out bool fromSettings);
            AdjustRuntime first = AdjustRuntimes.Resolve(new Services(null), _settings, "test", out bool standalone);
            AdjustRuntime second = AdjustRuntimes.Resolve(null, _settings, "test", out _);

            Assert.That(registered, Is.SameAs(_runtime));
            Assert.That(fromSettings, Is.False);
            Assert.That(standalone, Is.True);
            Assert.That(second, Is.SameAs(first), "the provider and the reporter share one runtime");
            Assert.Throws<InvalidOperationException>(() => AdjustRuntimes.Resolve(null, null, "test", out _));
        }

        [Test]
        public async Task Provider_RunsItsTrackersFromInitializationUntilDisposal()
        {
            var tracker = new RecordingLifetime();
            var provider = new AdjustAnalyticsProvider(_runtime, () => new[] { tracker });

            await provider.InitializeAsync(true);
            await provider.InitializeAsync(true);
            provider.Dispose();

            Assert.That(tracker.Calls, Is.EqualTo(new[] { "init", "shutdown" }));
            Assert.That(_sdk.Starts, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator Provider_StartedOffTheMainThread_RunsTheTrackersOnTheMainThread()
        {
            int main = Thread.CurrentThread.ManagedThreadId;
            var tracker = new RecordingLifetime();
            var provider = new AdjustAnalyticsProvider(_runtime, () => new[] { tracker });

            Task initialize = Task.Run(() => provider.InitializeAsync(true));
            while (!initialize.IsCompleted)
            {
                yield return null;
            }

            Assert.That(initialize.Exception, Is.Null);
            Assert.That(tracker.InitializeThread, Is.EqualTo(main));
        }

        [UnityTest]
        public IEnumerator Provider_WithoutAToken_StartedOffTheMainThread_WarnsAndStaysOff()
        {
            AdjustConfig empty = ScriptableObject.CreateInstance<AdjustConfig>();
            empty.name = "Empty";
            var provider = new AdjustAnalyticsProvider(new AdjustRuntime(empty, _sdk));
            LogAssert.Expect(LogType.Warning, "Empty: no Adjust app token for this platform, so Adjust stays off.");

            Task initialize = Task.Run(() => provider.InitializeAsync(true));
            while (!initialize.IsCompleted)
            {
                yield return null;
            }

            UnityEngine.Object.DestroyImmediate(empty);
            Assert.That(initialize.Exception, Is.Null);
            Assert.That(_sdk.Starts, Is.Zero);
        }

        private sealed class Services : IServiceProvider
        {
            private readonly AdjustRuntime _runtime;

            public Services(AdjustRuntime runtime) => _runtime = runtime;

            public object GetService(Type serviceType) => serviceType == typeof(AdjustRuntime) ? _runtime : null;
        }

        private sealed class RecordingLifetime : UnityArchitect.Platforms.Unity.Scene.ISceneServiceLifetime
        {
            public readonly List<string> Calls = new List<string>();

            public int InitializeThread { get; private set; }

            public Cysharp.Threading.Tasks.UniTask InitializeAsync(CancellationToken cancellationToken = default)
            {
                InitializeThread = Thread.CurrentThread.ManagedThreadId;
                Calls.Add("init");
                return Cysharp.Threading.Tasks.UniTask.CompletedTask;
            }

            public Cysharp.Threading.Tasks.UniTask ShutdownAsync(CancellationToken cancellationToken = default)
            {
                Calls.Add("shutdown");
                return Cysharp.Threading.Tasks.UniTask.CompletedTask;
            }
        }

        private static AdvertisingRevenue Revenue(string provider) => new AdvertisingRevenue(
            "interstitial", "interstitial", AdvertisingBehavior.Fullscreen, provider, "AppLovin", 0.02m, "USD");

        private static IAPPurchaseReport Report(double price) => new IAPPurchaseReport
        {
            OrderId = "order", TransactionId = "txn", ProductId = "coins", Price = price, CurrencyCode = "USD",
        };

        private sealed class FakeAdjustSdk : IAdjustSdk
        {
            private Action<string> _adid;

            public int Starts { get; private set; }
            public int AdidRequests { get; private set; }
            public List<bool> EnabledStates { get; } = new List<bool>();
            public List<AdjustEventRequest> Events { get; } = new List<AdjustEventRequest>();
            public List<string> AdRevenue { get; } = new List<string>();

            public void Start(AdjustConfig settings, Action<AdjustAttributionInfo> attributionChanged) => Starts++;

            public void SetEnabled(bool enabled) => EnabledStates.Add(enabled);

            public List<string> Calls { get; } = new List<string>();

            public void TrackEvent(AdjustEventRequest request) => Events.Add(request);

            public void TrackAdRevenue(AdjustAdRevenueRequest request) =>
                AdRevenue.Add($"{request.Source}:" +
                    $"{request.Revenue.ToString(System.Globalization.CultureInfo.InvariantCulture)}:" +
                    $"{request.Currency}:{request.Network}:{request.Placement}");

            public void TrackMeasurementConsent(bool consent) => Calls.Add($"consent:{consent}");

            public void TrackThirdPartySharing(AdjustThirdPartySharingRequest request) =>
                Calls.Add($"sharing:{request.Enabled}:{request.GranularOptions.Count}");

            public void GdprForgetMe() => Calls.Add("forget");

            public void SetPushToken(string pushToken) => Calls.Add($"push:{pushToken}");

            public void AddGlobalCallbackParameter(string key, string value) => Calls.Add($"callback:{key}={value}");

            public void RemoveGlobalCallbackParameter(string key) => Calls.Add($"-callback:{key}");

            public void AddGlobalPartnerParameter(string key, string value) => Calls.Add($"partner:{key}={value}");

            public void RemoveGlobalPartnerParameter(string key) => Calls.Add($"-partner:{key}");

            public void GetAdvertisingId(Action<string> callback) => callback("gaid");

            public void GetSdkVersion(Action<string> callback) => callback("unity5.8.0");

            public void GetAdid(Action<string> callback)
            {
                AdidRequests++;
                _adid = callback;
            }

            public void CompleteAdid(string adid) => _adid(adid);
        }
   
        private sealed class FixedDeviceIds : IIAPDeviceIdSource
        {
            public Task<IAPDeviceIds> GetAsync(CancellationToken cancellationToken) =>
                Task.FromResult(new IAPDeviceIds("dev", "vendor"));
        }
    }
}
