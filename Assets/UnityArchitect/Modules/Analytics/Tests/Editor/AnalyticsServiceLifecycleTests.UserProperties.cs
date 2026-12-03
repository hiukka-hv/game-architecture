using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;

namespace UnityArchitect.Systems.Analytics.Tests
{
    public sealed partial class AnalyticsServiceLifecycleTests
    {
        [Test]
        public void UserProperty_DefaultStruct_RejectsBeforeProviderValidation()
        {
            using var provider = new LifecycleAnalyticsProvider();
            using var service = CreateService(provider);

            Assert.Throws<ArgumentException>(() => service.SetUserProperties(new[] { default(AnalyticsUserProperty) }));

            Assert.That(provider.UserPropertyValidationCount, Is.Zero);
            Assert.That(service.Current.PendingUserPropertyCount, Is.Zero);
        }

        [Test]
        public void UserProperty_NameExceedsLimit_RejectsSetAndClearBeforeProvider()
        {
            using var provider = new LifecycleAnalyticsProvider();
            using var service = new AnalyticsService(provider, new AnalyticsOptions(maximumStringLength: 4));

            Assert.Throws<ArgumentException>(() => service.SetUserProperty("level", AnalyticsValue.FromInteger(1)));
            Assert.Throws<ArgumentException>(() => service.ClearUserProperty("level"));

            Assert.That(provider.UserPropertyValidationCount, Is.Zero);
            Assert.That(service.Current.PendingUserPropertyCount, Is.Zero);
        }

        [Test]
        public async Task UserProperty_NormalizedNameAtLimit_IsAccepted()
        {
            using var provider = new LifecycleAnalyticsProvider();
            using var service = new AnalyticsService(provider, new AnalyticsOptions(maximumStringLength: 4));
            service.SetUserProperty(" name ", AnalyticsValue.FromInteger(1));

            await service.InitializeAsync();

            Assert.That(provider.AppliedUserProperties.Count, Is.EqualTo(1));
            Assert.That(provider.AppliedUserProperties[0].Name, Is.EqualTo("name"));
        }

        [Test]
        public async Task UserProperty_ClearAtLimit_PreservesClearContract()
        {
            using var provider = new LifecycleAnalyticsProvider();
            using var service = new AnalyticsService(provider, new AnalyticsOptions(maximumStringLength: 4));
            service.ClearUserProperty("name");

            await service.InitializeAsync();

            Assert.That(provider.AppliedUserProperties.Count, Is.EqualTo(1));
            Assert.That(provider.AppliedUserProperties[0].HasValue, Is.False);
            Assert.That(provider.AppliedUserProperties[0].Name, Is.EqualTo("name"));
        }

        [Test]
        public void PropertyMutation_DuplicateNormalizedNames_RejectsEntireBatch()
        {
            using var provider = new LifecycleAnalyticsProvider();
            using var service = CreateService(provider);
            var batch = new[]
            {
                AnalyticsUserProperty.Set("level", AnalyticsValue.FromInteger(1)),
                AnalyticsUserProperty.Set(" level ", AnalyticsValue.FromInteger(2))
            };

            Assert.Throws<ArgumentException>(() => service.SetUserProperties(batch));
            Assert.That(service.Current.PendingUserPropertyCount, Is.Zero);
        }

        [Test]
        public async Task PropertyMutation_InputChangedDuringValidation_CommitsCapturedValues()
        {
            using var provider = new LifecycleAnalyticsProvider();
            using var service = CreateService(provider);
            var original = AnalyticsUserProperty.Set("level", AnalyticsValue.FromInteger(1));
            var batch = new[] { original };
            provider.OnUserPropertyValidation = _ => batch[0] = AnalyticsUserProperty.Set("level", AnalyticsValue.FromInteger(2));

            service.SetUserProperties(batch);
            await service.InitializeAsync();

            CollectionAssert.AreEqual(new[] { original }, provider.AppliedUserProperties);
        }

        [Test]
        public async Task PropertyMutation_InvalidBulkEntry_DoesNotPartiallyCommit()
        {
            using var provider = new LifecycleAnalyticsProvider();
            using var service = CreateService(provider);
            var original = AnalyticsUserProperty.Set("level", AnalyticsValue.FromInteger(1));
            service.SetUserProperties(new[] { original });

            Assert.Throws<ArgumentException>(() => service.SetUserProperties(new[]
            {
                AnalyticsUserProperty.Set("level", AnalyticsValue.FromInteger(2)),
                default(AnalyticsUserProperty)
            }));
            await service.InitializeAsync();

            CollectionAssert.AreEqual(new[] { original }, provider.AppliedUserProperties);
        }

        [Test]
        public async Task PropertyMutation_SingleAndBulkUpdates_UseLatestValueAndClearMarker()
        {
            using var provider = new LifecycleAnalyticsProvider();
            using var service = CreateService(provider);
            service.SetUserProperty("level", AnalyticsValue.FromInteger(1));
            service.SetUserProperties(new[] { AnalyticsUserProperty.Set("level", AnalyticsValue.FromInteger(2)) });
            service.ClearUserProperty("level");
            await service.InitializeAsync();

            CollectionAssert.AreEqual(new[] { AnalyticsUserProperty.Clear("level") }, provider.AppliedUserProperties);
        }

        [Test]
        public async Task SetUserProperties_WhenDuplicate_RejectsWholeBatch()
        {
            var provider = new LifecycleAnalyticsProvider();
            using var service = CreateService(provider);

            Assert.Throws<ArgumentException>(
                () => service.SetUserProperties(
                    new[]
                    {
                        AnalyticsUserProperty.Set(
                            "player_level",
                            AnalyticsValue.FromInteger(1)),
                        AnalyticsUserProperty.Set(
                            "player_level",
                            AnalyticsValue.FromInteger(2))
                    }));

            Assert.That(service.Current.PendingUserPropertyCount, Is.Zero);
            await service.InitializeAsync();
            Assert.That(provider.AppliedUserProperties, Is.Empty);
        }

        [Test]
        public async Task ClearUserProperty_WhenLatestBeforeInitialization_AppliesClear()
        {
            var provider = new LifecycleAnalyticsProvider();
            using var service = CreateService(provider);

            service.SetUserProperty(
                "player_level",
                AnalyticsValue.FromInteger(8));
            service.ClearUserProperty("player_level");

            await service.InitializeAsync();

            Assert.That(provider.AppliedUserProperties.Count, Is.EqualTo(1));
            Assert.That(provider.AppliedUserProperties[0].Name,
                Is.EqualTo("player_level"));
            Assert.That(provider.AppliedUserProperties[0].HasValue, Is.False);
        }

        [Test]
        public async Task UserPropertySource_WhenFailureRaised_RecordsDegradedState()
        {
            var provider = new LifecycleAnalyticsProvider();
            var source = new ManualAnalyticsUserPropertySource();
            using var service = CreateService(
                provider,
                userPropertySource: source);
            await service.InitializeAsync();

            source.RaiseFailure(
                new InvalidOperationException("Variable conversion failed."));

            Assert.That(service.Current.State,
                Is.EqualTo(AnalyticsServiceState.Degraded));
            Assert.That(service.Current.LastError,
                Does.Contain("Variable conversion failed"));
        }
    }
}
