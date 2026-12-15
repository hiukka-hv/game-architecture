using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Threading;
using System.Xml;
using UnityEditor.Build;
using UnityArchitect.Platforms.Unity.Analytics.Firebase.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.Analytics.Firebase;
using UnityArchitect.Systems.Analytics;

namespace UnityArchitect.Platforms.Unity.Analytics.Firebase.Tests
{
    [TestFixture]
    public sealed class FirebaseAnalyticsProviderTests
    {
        [Test]
        public void Validate_WhenConfigMatchesFirebaseLimits_AcceptsConfig()
        {
            AnalyticsConfig config = CreateConfig(
                maximumProperties: 25,
                maximumStringLength: 100);
            FirebaseAnalyticsProviderFactoryAsset factory =
                ScriptableObject.CreateInstance<
                    FirebaseAnalyticsProviderFactoryAsset>();

            try
            {
                Assert.DoesNotThrow(() => factory.Validate(config));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(factory);
                UnityEngine.Object.DestroyImmediate(config);
            }
        }

        [Test]
        public void Validate_WhenConfigExceedsFirebaseLimits_RejectsConfig()
        {
            AnalyticsConfig propertiesTooLarge = CreateConfig(
                maximumProperties: 26,
                maximumStringLength: 100);
            AnalyticsConfig stringsTooLarge = CreateConfig(
                maximumProperties: 25,
                maximumStringLength: 101);
            FirebaseAnalyticsProviderFactoryAsset factory =
                ScriptableObject.CreateInstance<
                    FirebaseAnalyticsProviderFactoryAsset>();

            try
            {
                Assert.Throws<InvalidOperationException>(
                    () => factory.Validate(propertiesTooLarge));
                Assert.Throws<InvalidOperationException>(
                    () => factory.Validate(stringsTooLarge));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(factory);
                UnityEngine.Object.DestroyImmediate(stringsTooLarge);
                UnityEngine.Object.DestroyImmediate(propertiesTooLarge);
            }
        }

        [Test]
        public void CreateProvider_WhenCalled_ReturnsIndependentProviders()
        {
            FirebaseAnalyticsProviderFactoryAsset factory =
                ScriptableObject.CreateInstance<
                    FirebaseAnalyticsProviderFactoryAsset>();

            try
            {
                using IAnalyticsProvider first =
                    factory.CreateProvider(null);
                using IAnalyticsProvider second =
                    factory.CreateProvider(null);

                Assert.That(first, Is.Not.Null);
                Assert.That(second, Is.Not.Null);
                Assert.That(first, Is.Not.SameAs(second));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(factory);
            }
        }

        [Test]
        public void Track_WhenEventNameViolatesProviderRule_RejectsBeforeQueue()
        {
            using (IApplication application = BuildApplication())
            {
                IAnalyticsService service = application.Services
                    .GetRequiredService<IAnalyticsService>();

                Assert.Throws<ArgumentException>(
                    () => service.Track("1_invalid"));
                Assert.That(service.Current.PendingEventCount, Is.Zero);
                Assert.That(service.Current.DroppedEventCount, Is.Zero);
            }
        }

        [Test]
        public void Track_WhenPayloadIsValid_UsesCollectionPolicyWithoutSdk()
        {
            using (IApplication application = BuildApplication())
            {
                IAnalyticsService service = application.Services
                    .GetRequiredService<IAnalyticsService>();

                AnalyticsTrackResult result = service.Track(
                    "level_started",
                    new Dictionary<string, AnalyticsValue>
                    {
                        ["level"] = AnalyticsValue.FromInteger(3),
                        ["is_retry"] = AnalyticsValue.FromBoolean(false)
                    });

                Assert.That(
                    result.Status,
                    Is.EqualTo(
                        AnalyticsTrackStatus.DroppedCollectionDisabled));
                Assert.That(service.Current.PendingEventCount, Is.Zero);
                Assert.That(service.Current.DroppedEventCount, Is.EqualTo(1));
            }
        }

        [Test]
        public void SetUserProperty_WhenNameIsReserved_RejectsBeforeMutation()
        {
            using (IApplication application = BuildApplication())
            {
                IAnalyticsService service = application.Services
                    .GetRequiredService<IAnalyticsService>();

                Assert.Throws<ArgumentException>(
                    () => service.SetUserProperty(
                        "age",
                        AnalyticsValue.FromInteger(18)));
                Assert.That(
                    service.Current.PendingUserPropertyCount,
                    Is.Zero);
            }
        }

        [Test]
        public async Task InitializeAsync_WhenCollectionDisabled_IsLocalAndIdempotent()
        {
            using (IApplication application = BuildApplication())
            {
                IAnalyticsService service = application.Services
                    .GetRequiredService<IAnalyticsService>();

                await service.InitializeAsync();
                await service.InitializeAsync();

                Assert.That(service.Current.State,
                    Is.EqualTo(AnalyticsServiceState.Ready));
                Assert.That(service.Current.IsInitialized, Is.True);
                Assert.That(service.Current.CollectionEnabled, Is.False);
            }
        }

        [Test]
        public void NameValidation_UnicodeDigit_RejectsEventParameterAndProperty()
        {
            using IApplication application = BuildApplication();
            IAnalyticsService service = application.Services.GetRequiredService<IAnalyticsService>();
            Assert.Throws<ArgumentException>(() => service.Track("level_\u0661"));
            Assert.Throws<ArgumentException>(() => service.Track("level", new Dictionary<string, AnalyticsValue>
            {
                ["param_\u0661"] = AnalyticsValue.FromInteger(1)
            }));
            Assert.Throws<ArgumentException>(() => service.SetUserProperty("level_\u0661", AnalyticsValue.FromInteger(1)));
            Assert.That(service.Current.PendingEventCount, Is.Zero);
            Assert.That(service.Current.PendingUserPropertyCount, Is.Zero);
        }

        [Test]
        public void PropertyBatch_AtLimit_ClearsBeforeSets()
        {
            var active = new List<string>();
            for (int index = 0; index < FirebaseAnalyticsProvider.MaximumUserPropertyCount; index++)
            {
                active.Add($"property_{index}");
            }

            AnalyticsUserProperty clear = AnalyticsUserProperty.Clear(active[0]);
            AnalyticsUserProperty set = AnalyticsUserProperty.Set("replacement", AnalyticsValue.FromInteger(1));
            AnalyticsUserProperty[] batch = FirebaseAnalyticsProvider.PrepareUserPropertyBatch(new[] { set, clear }, active);
            CollectionAssert.AreEqual(new[] { clear, set }, batch);
        }

        [Test]
        public void PropertyBatch_DuplicateNames_RejectsBeforeSdk()
        {
            var property = AnalyticsUserProperty.Set("level", AnalyticsValue.FromInteger(1));
            Assert.Throws<ArgumentException>(() => FirebaseAnalyticsProvider.PrepareUserPropertyBatch(
                new[] { property, AnalyticsUserProperty.Clear("level") }, Array.Empty<string>()));
        }

        [Test]
        public void PropertyBatch_ExceedsLimit_RejectsBeforeSdk()
        {
            var active = new List<string>();
            for (int index = 0; index < FirebaseAnalyticsProvider.MaximumUserPropertyCount; index++)
            {
                active.Add($"property_{index}");
            }

            Assert.Throws<InvalidOperationException>(() => FirebaseAnalyticsProvider.PrepareUserPropertyBatch(
                new[] { AnalyticsUserProperty.Set("replacement", AnalyticsValue.FromInteger(1)) }, active));
        }

        [Test]
        public void UserId_WhenInBatch_DoesNotCountTowardPropertyLimit()
        {
            var active = new List<string>();
            for (int index = 0; index < FirebaseAnalyticsProvider.MaximumUserPropertyCount; index++)
            {
                active.Add($"property_{index}");
            }

            AnalyticsUserProperty userId = AnalyticsUserProperty.Set(
                AnalyticsUserProperty.UserIdName, AnalyticsValue.FromString("player-42"));

            Assert.That(
                FirebaseAnalyticsProvider.PrepareUserPropertyBatch(new[] { userId }, active),
                Is.EqualTo(new[] { userId }));
        }

        [Test]
        public void UserId_WhenEmptyOrTooLong_IsRejected()
        {
            var provider = new FirebaseAnalyticsProvider();

            Assert.Throws<ArgumentException>(() => provider.ValidateUserProperty(
                AnalyticsUserProperty.Set(AnalyticsUserProperty.UserIdName, AnalyticsValue.FromString(string.Empty))));
            Assert.Throws<ArgumentException>(() => provider.ValidateUserProperty(
                AnalyticsUserProperty.Set(
                    AnalyticsUserProperty.UserIdName,
                    AnalyticsValue.FromString(new string('a', FirebaseAnalyticsProvider.MaximumUserIdLength + 1)))));
            Assert.DoesNotThrow(() => provider.ValidateUserProperty(
                AnalyticsUserProperty.Set(AnalyticsUserProperty.UserIdName, AnalyticsValue.FromString("player-42"))));
        }

        [Test]
        public void PropertyBatch_InputMutation_DoesNotChangeCapturedBatch()
        {
            var original = AnalyticsUserProperty.Set("level", AnalyticsValue.FromInteger(1));
            var input = new[] { original };
            AnalyticsUserProperty[] captured = FirebaseAnalyticsProvider.PrepareUserPropertyBatch(input, Array.Empty<string>());
            input[0] = AnalyticsUserProperty.Clear("level");
            CollectionAssert.AreEqual(new[] { original }, captured);
        }

        [Test]
        public void EventBatch_InvalidLaterEntry_RejectsBeforeDelivery()
        {
            using var provider = new FirebaseAnalyticsProvider();
            AnalyticsEvent valid = CaptureEvent();
            Assert.Throws<ArgumentException>(() => provider.CaptureValidatedEvents(new AnalyticsEvent[] { valid, null }));
        }

        [Test]
        public void EventBatch_CapturesImmutableReferences()
        {
            using var provider = new FirebaseAnalyticsProvider();
            AnalyticsEvent valid = CaptureEvent();
            var input = new[] { valid };
            AnalyticsEvent[] captured = provider.CaptureValidatedEvents(input);
            input[0] = null;
            Assert.That(captured[0], Is.SameAs(valid));
        }

        [Test]
        public void Provider_DisabledInitializationHonorsCancellation()
        {
            using var provider = new FirebaseAnalyticsProvider();
            using var cancellation = new CancellationTokenSource();
            cancellation.Cancel();
            Assert.CatchAsync<OperationCanceledException>(async () => await provider.InitializeAsync(false, cancellation.Token).ConfigureAwait(false));
        }

        [Test]
        public void AndroidManifest_WithoutFirebaseKeys_GetsEveryDefaultFalseOnce()
        {
            var document = new XmlDocument();
            document.LoadXml(Manifest(Launcher("com.unity3d.player.UnityPlayerGameActivity")));

            FirebaseAnalyticsAndroidManifestPostprocessor.Apply(document, false, true);
            string first = document.OuterXml;
            FirebaseAnalyticsAndroidManifestPostprocessor.Apply(document, false, true);

            Assert.That(document.OuterXml, Is.EqualTo(first));
            foreach (string key in FirebaseAnalyticsAndroidManifestPostprocessor.DisabledByDefault)
            {
                XmlNodeList nodes = document.SelectNodes(
                    $"/manifest/application/meta-data[@*[local-name()='name']='{key}']");
                Assert.That(nodes.Count, Is.EqualTo(1), key);
                Assert.That(nodes[0].SelectSingleNode("@*[local-name()='value']").Value, Is.EqualTo("false"), key);
            }
        }

        [Test]
        public void AndroidManifest_EnabledOrDuplicateKey_BecomesOneFalseKey()
        {
            var document = new XmlDocument();
            document.LoadXml(Manifest(Launcher("com.unity3d.player.UnityPlayerGameActivity") +
                "<meta-data a:name='firebase_analytics_collection_enabled' a:value='true'/>" +
                "<meta-data a:name='firebase_analytics_collection_enabled' a:value='false'/>"));

            FirebaseAnalyticsAndroidManifestPostprocessor.Apply(document, false, true);

            XmlNodeList nodes = document.SelectNodes(
                "/manifest/application/meta-data[@*[local-name()='name']='firebase_analytics_collection_enabled']");
            Assert.That(nodes.Count, Is.EqualTo(1));
            Assert.That(nodes[0].SelectSingleNode("@*[local-name()='value']").Value, Is.EqualTo("false"));
        }

        // Unity's custom manifest template lists both of its activities as launchers.
        [TestCase(true, false, "com.unity3d.player.UnityPlayerActivity")]
        [TestCase(false, true, "com.unity3d.player.UnityPlayerGameActivity")]
        public void AndroidManifest_FromUnitysTemplate_KeepsTheEntrysLauncher(bool activity, bool gameActivity,
            string kept)
        {
            var document = new XmlDocument();
            document.LoadXml(Manifest(Launcher("com.unity3d.player.UnityPlayerActivity") +
                                      Launcher("com.unity3d.player.UnityPlayerGameActivity")));

            FirebaseAnalyticsAndroidManifestPostprocessor.Apply(document, activity, gameActivity);

            XmlNodeList activities = document.SelectNodes("/manifest/application/activity");
            Assert.That(activities.Count, Is.EqualTo(1));
            Assert.That(activities[0].SelectSingleNode("@*[local-name()='name']").Value, Is.EqualTo(kept));
        }

        [Test]
        public void AndroidManifest_WithoutALauncherOrTwoForBothEntries_StopsTheBuild()
        {
            var none = new XmlDocument();
            none.LoadXml(Manifest(string.Empty));
            var other = new XmlDocument();
            other.LoadXml(Manifest(Launcher("com.unity3d.player.UnityPlayerActivity")));
            var two = new XmlDocument();
            two.LoadXml(Manifest(Launcher("com.unity3d.player.UnityPlayerActivity") +
                                 Launcher("com.unity3d.player.UnityPlayerGameActivity")));

            Assert.Throws<BuildFailedException>(() =>
                FirebaseAnalyticsAndroidManifestPostprocessor.Apply(none, false, true));
            Assert.DoesNotThrow(() => FirebaseAnalyticsAndroidManifestPostprocessor.Apply(other, false, true),
                "one launcher is kept even when it is not the entry's");
            Assert.Throws<BuildFailedException>(() =>
                FirebaseAnalyticsAndroidManifestPostprocessor.Apply(two, true, true));
        }

        [Test]
        public void Consent_FollowsCollectionForAnalyticsAndKeepsAdvertisingDenied()
        {
            IReadOnlyDictionary<string, bool> allowed = FirebaseAnalyticsProvider.DescribeConsent(true);
            IReadOnlyDictionary<string, bool> denied = FirebaseAnalyticsProvider.DescribeConsent(false);

            Assert.That(allowed["AnalyticsStorage"], Is.True);
            Assert.That(denied["AnalyticsStorage"], Is.False);
            Assert.That(allowed["AdStorage"], Is.False);
            Assert.That(allowed["AdUserData"], Is.False);
            Assert.That(allowed["AdPersonalization"], Is.False);
        }

        [Test]
        public void IosPlist_SetsEveryDefaultFalse()
        {
            var document = new XmlDocument();
            document.LoadXml("<plist><dict><key>GOOGLE_ANALYTICS_DEFAULT_ALLOW_ANALYTICS_STORAGE</key><true/></dict></plist>");

            FirebaseAnalyticsIosPostprocessor.SetDefaultsDisabled(document);

            foreach (string key in FirebaseAnalyticsIosPostprocessor.DisabledByDefault)
            {
                XmlNodeList keys = document.SelectNodes($"/plist/dict/key[text()='{key}']");
                Assert.That(keys.Count, Is.EqualTo(1), key);
                Assert.That(keys[0].NextSibling.Name, Is.EqualTo("false"), key);
            }
        }

        [Test]
        public void IosPlist_DuplicateCollectionKeys_AreReplacedIdempotently()
        {
            var document = new XmlDocument();
            document.LoadXml("<plist><dict><key>FIREBASE_ANALYTICS_COLLECTION_ENABLED</key><true/>" +
                             "<key>FIREBASE_ANALYTICS_COLLECTION_ENABLED</key><false/><key>Other</key><string>keep</string></dict></plist>");
            FirebaseAnalyticsIosPostprocessor.SetCollectionDisabled(document);
            string first = document.OuterXml;
            FirebaseAnalyticsIosPostprocessor.SetCollectionDisabled(document);
            Assert.That(document.OuterXml, Is.EqualTo(first));
            Assert.That(document.SelectNodes("/plist/dict/key[text()='FIREBASE_ANALYTICS_COLLECTION_ENABLED']").Count, Is.EqualTo(1));
            Assert.That(document.SelectSingleNode("/plist/dict/key[text()='Other']/following-sibling::*[1]").InnerText, Is.EqualTo("keep"));
        }

        [Test]
        public void AdbDevices_ParserIgnoresDaemonMessages()
        {
            var devices = FirebaseAnalyticsDebugModeController.ParseDevices(
                "* daemon started successfully *\nList of devices attached\nserial1\tdevice\nserial2\tunauthorized\n");
            Assert.That(devices.Count, Is.EqualTo(2));
            Assert.That(devices[0].Id, Is.EqualTo("serial1"));
            Assert.That(devices[1].State, Is.EqualTo("unauthorized"));
        }

        private static string Manifest(string applicationContent)
        {
            return "<manifest xmlns:a='http://schemas.android.com/apk/res/android'><application>" +
                   applicationContent + "</application></manifest>";
        }

        private static string Launcher(string activity)
        {
            return $"<activity a:name='{activity}'><intent-filter>" +
                   "<action a:name='android.intent.action.MAIN'/>" +
                   "<category a:name='android.intent.category.LAUNCHER'/></intent-filter></activity>";
        }

        private static AnalyticsEvent CaptureEvent()
        {
            var observer = new CaptureEventObserver();
            using IApplication application = BuildApplication(observer);
            application.Services.GetRequiredService<IAnalyticsService>().Track("valid");
            Assert.That(observer.Event, Is.Not.Null);
            return observer.Event;
        }

        private sealed class CaptureEventObserver : IAnalyticsEventObserver
        {
            public AnalyticsEvent Event { get; private set; }

            public void Observe(AnalyticsEvent analyticsEvent, AnalyticsTrackResult result)
            {
                Event = analyticsEvent;
            }
        }

        private static IApplication BuildApplication(IAnalyticsEventObserver observer = null)
        {
            FirebaseAnalyticsProviderFactoryAsset factory =
                ScriptableObject.CreateInstance<
                    FirebaseAnalyticsProviderFactoryAsset>();
            IAnalyticsProvider provider = factory.CreateProvider(null);
            UnityEngine.Object.DestroyImmediate(factory);

            var builder = new ApplicationBuilder();
            builder.Services.AddSingleton(
                new AnalyticsOptions(
                    collectionEnabled: false,
                    maximumPropertiesPerEvent: 25,
                    maximumStringLength: 100));
            builder.Services.AddSingleton<IAnalyticsProvider>(provider);
            if (observer != null)
            {
                builder.Services.AddSingleton<IAnalyticsEventObserver>(observer);
            }

            new AnalyticsModule().ConfigureServices(builder.Services);
            return builder.Build();
        }

        private static AnalyticsConfig CreateConfig(
            int maximumProperties,
            int maximumStringLength)
        {
            AnalyticsConfig config =
                ScriptableObject.CreateInstance<AnalyticsConfig>();
            var serialized = new SerializedObject(config);
            serialized.FindProperty("maximumPropertiesPerEvent").intValue =
                maximumProperties;
            serialized.FindProperty("maximumStringLength").intValue =
                maximumStringLength;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return config;
        }
    }
}
