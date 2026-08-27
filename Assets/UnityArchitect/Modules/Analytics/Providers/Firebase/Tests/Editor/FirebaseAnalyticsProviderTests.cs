using System;
using System.Collections.Generic;
using System.Threading.Tasks;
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

        private static IApplication BuildApplication()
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
