using System;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Advertising;

namespace UnityArchitect.Systems.Advertising.Tests
{
    [TestFixture]
    public sealed class SimulationAdvertisingGatewayTests
    {
        [Test]
        public async System.Threading.Tasks.Task ShowAsync_WhenRewarded_ReturnsRewardAndTelemetry()
        {
            SimulationRewardedAdAsset placement =
                CreatePlacement<SimulationRewardedAdAsset>("reward");
            SimulationAdvertisingProviderFactoryAsset provider = null;
            IAdvertisingGateway gateway = null;

            try
            {
                gateway = CreateGateway(placement, out provider);
                int impressions = 0;
                int revenueEvents = 0;
                gateway.ImpressionRecorded += _ => impressions++;
                gateway.RevenuePaid += revenue =>
                {
                    revenueEvents++;
                    Assert.That(revenue.CurrencyCode, Is.EqualTo("USD"));
                };
                await gateway.InitializeAsync(
                    new[] { placement.CreateDefinition() });
                await gateway.PreloadAsync(placement.PlacementKey);

                AdvertisingShowResult result = await gateway.ShowAsync(
                    new AdvertisingShowRequest(
                        "request-1",
                        placement.PlacementKey));

                Assert.That(result.RewardEarned, Is.True);
                Assert.That(impressions, Is.EqualTo(1));
                Assert.That(revenueEvents, Is.EqualTo(1));
                Assert.That(
                    gateway.Current.Placements[0].Availability,
                    Is.EqualTo(AdvertisingAvailability.Ready));
            }
            finally
            {
                gateway?.Dispose();
                Destroy(provider);
                Destroy(placement);
            }
        }

        [Test]
        public async System.Threading.Tasks.Task ShowAsync_WhenNotPreloaded_ReturnsNotReadyWithoutTelemetry()
        {
            SimulationRewardedAdAsset placement =
                CreatePlacement<SimulationRewardedAdAsset>("reward");
            SimulationAdvertisingProviderFactoryAsset provider = null;
            IAdvertisingGateway gateway = null;

            try
            {
                gateway = CreateGateway(placement, out provider);
                int impressions = 0;
                gateway.ImpressionRecorded += _ => impressions++;
                await gateway.InitializeAsync(
                    new[] { placement.CreateDefinition() });

                AdvertisingShowResult result = await gateway.ShowAsync(
                    new AdvertisingShowRequest(
                        "request-2",
                        placement.PlacementKey));

                Assert.That(
                    result.Status,
                    Is.EqualTo(AdvertisingShowStatus.NotReady));
                Assert.That(impressions, Is.Zero);
            }
            finally
            {
                gateway?.Dispose();
                Destroy(provider);
                Destroy(placement);
            }
        }

        [Test]
        public async System.Threading.Tasks.Task DisplayOperations_WhenNative_UpdateVisibilityLayoutAndDestroy()
        {
            SimulationNativeAdAsset placement =
                CreatePlacement<SimulationNativeAdAsset>("native-slot");
            SimulationAdvertisingProviderFactoryAsset provider = null;
            IAdvertisingGateway gateway = null;

            try
            {
                gateway = CreateGateway(placement, out provider);
                await gateway.InitializeAsync(
                    new[] { placement.CreateDefinition() });
                await gateway.PreloadAsync(placement.PlacementKey);

                AdvertisingOperationResult shown =
                    await gateway.SetDisplayVisibleAsync(
                        placement.PlacementKey,
                        true);
                var nativeGateway = (IAdvertisingNativeOverlayGateway)gateway;
                AdvertisingOperationResult positioned =
                    await nativeGateway.UpdateNativeOverlayAsync(
                        new AdvertisingNativeOverlayRequest(
                            placement.PlacementKey,
                            new AdvertisingNativeOverlayRect(
                                0f,
                                0f,
                                0.5f,
                                0.25f)));
                AdvertisingOperationResult destroyed =
                    await gateway.DestroyDisplayAsync(
                        placement.PlacementKey);

                Assert.That(shown.Succeeded, Is.True);
                Assert.That(positioned.Succeeded, Is.True);
                Assert.That(destroyed.Succeeded, Is.True);
                Assert.That(gateway.Current.Placements[0].IsVisible, Is.False);
                Assert.That(
                    gateway.Current.Placements[0].Availability,
                    Is.EqualTo(AdvertisingAvailability.Unknown));
            }
            finally
            {
                gateway?.Dispose();
                Destroy(provider);
                Destroy(placement);
            }
        }

        [Test]
        public void CreateGateway_WhenPlacementsMissing_RejectsInvalidProviderSetup()
        {
            var provider = ScriptableObject.CreateInstance<
                SimulationAdvertisingProviderFactoryAsset>();

            try
            {
                Assert.Throws<InvalidOperationException>(
                    () => provider.CreateGateway(
                        Array.Empty<AdvertisingPlacementAsset>()));
            }
            finally
            {
                Destroy(provider);
            }
        }

        [Test]
        public async System.Threading.Tasks.Task Dispose_WhenCalledRepeatedly_IsIdempotent()
        {
            SimulationRewardedAdAsset placement =
                CreatePlacement<SimulationRewardedAdAsset>("reward");
            SimulationAdvertisingProviderFactoryAsset provider = null;
            IAdvertisingGateway gateway = null;

            try
            {
                gateway = CreateGateway(placement, out provider);
                await gateway.InitializeAsync(
                    new[] { placement.CreateDefinition() });

                gateway.Dispose();
                gateway.Dispose();

                Assert.That(
                    gateway.Current.IsInitialized,
                    Is.False);
            }
            finally
            {
                gateway?.Dispose();
                Destroy(provider);
                Destroy(placement);
            }
        }

        [Test]
        public async System.Threading.Tasks.Task ShowAsync_WhenObserverThrows_PreservesRewardAndReadiness()
        {
            SimulationRewardedAdAsset placement = CreatePlacement<SimulationRewardedAdAsset>("reward");
            SimulationAdvertisingProviderFactoryAsset provider = null;
            IAdvertisingGateway gateway = null;
            try
            {
                gateway = CreateGateway(placement, out provider);
                await gateway.InitializeAsync(new[] { placement.CreateDefinition() });
                await gateway.PreloadAsync(placement.PlacementKey);
                int notifications = 0;
                gateway.Changed += _ => throw new InvalidOperationException("observer");
                gateway.Changed += _ => notifications++;
                gateway.ImpressionRecorded += _ => throw new InvalidOperationException("telemetry observer");

                AdvertisingShowResult result = await gateway.ShowAsync(new AdvertisingShowRequest("request", placement.PlacementKey));

                Assert.That(result.RewardEarned, Is.True);
                Assert.That(notifications, Is.EqualTo(2));
                Assert.That(gateway.Current.Placements[0].Availability, Is.EqualTo(AdvertisingAvailability.Ready));
            }
            finally
            {
                gateway?.Dispose();
                Destroy(provider);
                Destroy(placement);
            }
        }

        [Test]
        public async System.Threading.Tasks.Task InitializeAsync_WhenReplacementIsInvalid_PreservesPreviousCatalog()
        {
            SimulationRewardedAdAsset placement = CreatePlacement<SimulationRewardedAdAsset>("reward");
            SimulationAdvertisingProviderFactoryAsset provider = null;
            IAdvertisingGateway gateway = null;
            try
            {
                gateway = CreateGateway(placement, out provider);
                AdvertisingPlacementDefinition definition = placement.CreateDefinition();
                await gateway.InitializeAsync(new[] { definition });
                await gateway.PreloadAsync(placement.PlacementKey);

                Assert.Throws<ArgumentException>(() => gateway.InitializeAsync(new[] { definition, definition }));
                Assert.That(gateway.Current.Placements[0].Availability, Is.EqualTo(AdvertisingAvailability.Ready));
                Assert.That((await gateway.ShowAsync(new AdvertisingShowRequest("request", placement.PlacementKey))).RewardEarned, Is.True);
            }
            finally
            {
                gateway?.Dispose();
                Destroy(provider);
                Destroy(placement);
            }
        }

        private static IAdvertisingGateway CreateGateway(
            AdvertisingPlacementAsset placement,
            out SimulationAdvertisingProviderFactoryAsset provider)
        {
            provider = ScriptableObject.CreateInstance<
                SimulationAdvertisingProviderFactoryAsset>();
            var binding = new UnityAdvertisingProviderBinding();
            SetField(binding, "placement", placement);
            SetField(
                provider,
                "bindings",
                new[] { binding });
            return provider.CreateGateway(new[] { placement });
        }

        private static T CreatePlacement<T>(string placementKey)
            where T : AdvertisingPlacementAsset
        {
            T placement = ScriptableObject.CreateInstance<T>();
            SetField(placement, "placementKey", placementKey);
            return placement;
        }

        private static void SetField(
            object target,
            string fieldName,
            object value)
        {
            Type type = target.GetType();
            FieldInfo field = null;

            while (type != null && field == null)
            {
                field = type.GetField(
                    fieldName,
                    BindingFlags.Instance |
                    BindingFlags.NonPublic);
                type = type.BaseType;
            }

            Assert.That(
                field,
                Is.Not.Null,
                $"Missing serialized field '{fieldName}'.");
            field.SetValue(target, value);
        }

        private static void Destroy(UnityEngine.Object value)
        {
            if (value != null)
            {
                UnityEngine.Object.DestroyImmediate(value);
            }
        }
    }
}
