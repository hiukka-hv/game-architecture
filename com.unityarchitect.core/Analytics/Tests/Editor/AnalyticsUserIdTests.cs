using System;
using System.Threading.Tasks;
using NUnit.Framework;

namespace UnityArchitect.Systems.Analytics.Tests
{
    [TestFixture]
    public sealed class AnalyticsUserIdTests
    {
        [Test]
        public async Task SetUserId_WhenProviderIsReady_AppliesTheReservedProperty()
        {
            var provider = new RecordingAnalyticsProvider();
            using var service = new AnalyticsService(provider, new AnalyticsOptions());
            await service.InitializeAsync();

            service.SetUserId("player-42");
            await provider.WaitForUserPropertyCountAsync(1);

            Assert.That(provider.AppliedUserProperties[0].Name, Is.EqualTo(AnalyticsUserProperty.UserIdName));
            Assert.That(provider.AppliedUserProperties[0].Value.ToString(), Is.EqualTo("player-42"));
        }

        [Test]
        public async Task ClearUserId_AfterSet_AppliesAClear()
        {
            var provider = new RecordingAnalyticsProvider();
            using var service = new AnalyticsService(provider, new AnalyticsOptions());
            await service.InitializeAsync();
            service.SetUserId("player-42");
            await provider.WaitForUserPropertyCountAsync(1);

            service.ClearUserId();
            await provider.WaitForUserPropertyCountAsync(2);

            Assert.That(provider.AppliedUserProperties[1].Name, Is.EqualTo(AnalyticsUserProperty.UserIdName));
            Assert.That(provider.AppliedUserProperties[1].HasValue, Is.False);
        }

        [Test]
        public void SetUserId_WhenServiceIsNull_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => AnalyticsServiceExtensions.SetUserId(null, "x"));
            Assert.Throws<ArgumentNullException>(() => AnalyticsServiceExtensions.ClearUserId(null));
        }
    }
}
