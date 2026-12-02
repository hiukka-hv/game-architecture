using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityArchitect.Systems.Privacy;

namespace UnityArchitect.Platforms.Unity.Privacy.Tests
{
    [TestFixture]
    public sealed class PrivacyConsentServiceTests
    {
        private static readonly PrivacyConsentDefinition[] Purposes =
        {
            new PrivacyConsentDefinition("ads"),
            new PrivacyConsentDefinition("analytics")
        };

        [Test]
        public void CanCollect_BeforeInitialization_ReturnsFalse()
        {
            using (var service = new PrivacyConsentService(new ScriptedPrivacyConsentProvider(), Purposes))
            {
                Assert.That(service.CanCollect("ads"), Is.False);
                Assert.That(service.Current.State, Is.EqualTo(PrivacyConsentServiceState.Uninitialized));
            }
        }

        [Test]
        public async Task CanCollect_AfterInitialization_FollowsRecordedStatus()
        {
            var provider = new ScriptedPrivacyConsentProvider(
                Record("ads", PrivacyConsentStatus.Granted),
                Record("analytics", PrivacyConsentStatus.Denied));

            using (var service = new PrivacyConsentService(provider, Purposes))
            {
                await service.InitializeAsync();

                Assert.That(service.Current.State, Is.EqualTo(PrivacyConsentServiceState.Ready));
                Assert.That(service.CanCollect("ads"), Is.True);
                Assert.That(service.CanCollect("analytics"), Is.False);
            }
        }

        [Test]
        public async Task CanCollect_WhenConsentIsNotRequired_ReturnsTrue()
        {
            var provider = new ScriptedPrivacyConsentProvider(
                Record("ads", PrivacyConsentStatus.NotRequired),
                Record("analytics", PrivacyConsentStatus.NotRequired));

            using (var service = new PrivacyConsentService(provider, Purposes))
            {
                await service.InitializeAsync();

                Assert.That(service.CanCollect("analytics"), Is.True);
            }
        }

        [Test]
        public void CanCollect_WhenPurposeIsNotInCatalog_Throws()
        {
            using (var service = new PrivacyConsentService(new ScriptedPrivacyConsentProvider(), Purposes))
            {
                Assert.That(() => service.CanCollect("unknown"), Throws.TypeOf<ArgumentException>());
            }
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("has space")]
        public void CanCollect_WhenPurposeIdIsInvalid_Throws(string purposeId)
        {
            using (var service = new PrivacyConsentService(new ScriptedPrivacyConsentProvider(), Purposes))
            {
                Assert.That(() => service.CanCollect(purposeId), Throws.TypeOf<ArgumentException>());
            }
        }

        [Test]
        public async Task SetConsentAsync_WhenProviderDoesNotAcceptDecisions_ThrowsNotSupported()
        {
            var provider = new ScriptedPrivacyConsentProvider(
                Record("ads", PrivacyConsentStatus.Unknown),
                Record("analytics", PrivacyConsentStatus.Unknown));

            using (var service = new PrivacyConsentService(provider, Purposes))
            {
                await service.InitializeAsync();

                Assert.ThrowsAsync<NotSupportedException>(
                    () => service.SetConsentAsync("ads", PrivacyConsentStatus.Granted));
            }
        }

        [TestCase(PrivacyConsentStatus.Unknown)]
        [TestCase(PrivacyConsentStatus.NotRequired)]
        public void SetConsentAsync_WhenStatusIsNotADecision_Throws(PrivacyConsentStatus status)
        {
            using (var service = new PrivacyConsentService(new ScriptedPrivacyConsentProvider(), Purposes))
            {
                Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => service.SetConsentAsync("ads", status));
            }
        }

        [Test]
        public void CanCollect_AfterDispose_ThrowsObjectDisposed()
        {
            var service = new PrivacyConsentService(new ScriptedPrivacyConsentProvider(), Purposes);
            service.Dispose();

            Assert.That(() => service.CanCollect("ads"), Throws.TypeOf<ObjectDisposedException>());
            Assert.That(service.Current.State, Is.EqualTo(PrivacyConsentServiceState.Disposed));
        }

        private static PrivacyConsentRecord Record(string purposeId, PrivacyConsentStatus status)
        {
            return new PrivacyConsentRecord(purposeId, status, DateTimeOffset.UtcNow);
        }
    }
}
