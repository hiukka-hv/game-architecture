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
        public void AndroidManifest_XmlAttributeOrderAndNamespace_AcceptsFailClosedValues()
        {
            Assert.DoesNotThrow(() => FirebaseAnalyticsBuildValidator.ValidateFailClosedManifest(ValidManifest()));
        }

        [Test]
        public void AndroidManifest_CommentedMetadata_RejectsMissingDeclaration()
        {
            string manifest = ValidManifest().Replace(
                "<meta-data a:value='false' a:name='firebase_analytics_collection_enabled'/>",
                "<!-- <meta-data a:value='false' a:name='firebase_analytics_collection_enabled'/> -->");
            Assert.Throws<BuildFailedException>(() => FirebaseAnalyticsBuildValidator.ValidateFailClosedManifest(manifest));
        }

        [Test]
        public void AndroidManifest_DuplicateOrEnabledMetadata_Rejects()
        {
            string manifest = ValidManifest();
            Assert.Throws<BuildFailedException>(() => FirebaseAnalyticsBuildValidator.ValidateFailClosedManifest(
                manifest.Replace("a:value='false'", "a:value='true'")));
            Assert.Throws<BuildFailedException>(() => FirebaseAnalyticsBuildValidator.ValidateFailClosedManifest(
                manifest.Replace(
                    "</application>",
                    "<meta-data a:name='firebase_analytics_collection_enabled' a:value='false'/></application>")));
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

        private static string ValidManifest()
        {
            return "<manifest xmlns:a='http://schemas.android.com/apk/res/android'><application>" +
                   "<meta-data a:value='false' a:name='firebase_analytics_collection_enabled'/>" +
                   "<meta-data a:value='false' a:name='google_analytics_adid_collection_enabled'/>" +
                   "<meta-data a:value='false' a:name='google_analytics_default_allow_ad_personalization_signals'/>" +
                   "</application></manifest>";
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
