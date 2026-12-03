using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Privacy.AppOwned;
using UnityArchitect.Systems.Privacy;

namespace UnityArchitect.Platforms.Unity.Privacy.Tests
{
    [TestFixture]
    public sealed class AppOwnedPrivacyConsentProviderTests
    {
        private const string Prefix = "ua.tests.privacy.appowned";
        private const string Purpose = "analytics";
        private static readonly PrivacyConsentDefinition[] Purposes = { new PrivacyConsentDefinition(Purpose) };

        [SetUp]
        public void SetUp() => DeleteKeys();

        [TearDown]
        public void TearDown() => DeleteKeys();

        [Test]
        public async Task Initialize_WithNothingStored_IsUnknownAndDegraded()
        {
            using (var provider = Create(1))
            {
                await provider.InitializeAsync(Purposes);

                Assert.That(provider.Current.IsInitialized, Is.True);
                Assert.That(provider.Current.IsDegraded, Is.True);
                Assert.That(provider.Current.Records[0].Status, Is.EqualTo(PrivacyConsentStatus.Unknown));
            }
        }

        [TestCase(PrivacyConsentStatus.Granted)]
        [TestCase(PrivacyConsentStatus.Denied)]
        public async Task SetConsent_PersistsAndSurvivesNewProviderInstance(PrivacyConsentStatus status)
        {
            using (var first = Create(1))
            {
                await first.InitializeAsync(Purposes);
                await first.SetConsentAsync(Purpose, status);
                Assert.That(first.Current.IsDegraded, Is.False);
            }

            using (var second = Create(1))
            {
                await second.InitializeAsync(Purposes);

                Assert.That(second.Current.Records[0].Status, Is.EqualTo(status));
                Assert.That(second.Current.Records[0].UpdatedAtUtc, Is.GreaterThan(DateTimeOffset.UnixEpoch));
            }
        }

        [Test]
        public async Task Initialize_AfterPolicyVersionChange_BecomesUnknown()
        {
            using (var first = Create(1))
            {
                await first.InitializeAsync(Purposes);
                await first.SetConsentAsync(Purpose, PrivacyConsentStatus.Granted);
            }

            using (var renewed = Create(2))
            {
                await renewed.InitializeAsync(Purposes);

                Assert.That(renewed.Current.Records[0].Status, Is.EqualTo(PrivacyConsentStatus.Unknown));
                Assert.That(renewed.Current.IsDegraded, Is.True);
            }
        }

        [Test]
        public async Task SetConsent_DeniedAfterGranted_ReplacesDecision()
        {
            using (var provider = Create(1))
            {
                await provider.InitializeAsync(Purposes);
                await provider.SetConsentAsync(Purpose, PrivacyConsentStatus.Granted);
                await provider.SetConsentAsync(Purpose, PrivacyConsentStatus.Denied);

                Assert.That(provider.Current.Records[0].Status, Is.EqualTo(PrivacyConsentStatus.Denied));
                Assert.That(provider.Current.Records[0].CanCollect, Is.False);
            }
        }

        [Test]
        public async Task Refresh_WhenTimestampIsMissing_BecomesUnknown()
        {
            using (var provider = Create(1))
            {
                await provider.InitializeAsync(Purposes);
                await provider.SetConsentAsync(Purpose, PrivacyConsentStatus.Granted);
                PlayerPrefs.DeleteKey(Key("updated_at_utc"));

                await provider.RefreshAsync();

                Assert.That(provider.Current.Records[0].Status, Is.EqualTo(PrivacyConsentStatus.Unknown));
            }
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(99)]
        public async Task Refresh_WhenStoredValueIsNotADecision_BecomesUnknown(int raw)
        {
            using (var provider = Create(1))
            {
                await provider.InitializeAsync(Purposes);
                await provider.SetConsentAsync(Purpose, PrivacyConsentStatus.Granted);
                PlayerPrefs.SetInt(Key("status"), raw);

                await provider.RefreshAsync();

                Assert.That(provider.Current.Records[0].Status, Is.EqualTo(PrivacyConsentStatus.Unknown));
            }
        }

        [Test]
        public async Task Refresh_WhenTimestampIsNotANumber_BecomesUnknown()
        {
            using (var provider = Create(1))
            {
                await provider.InitializeAsync(Purposes);
                await provider.SetConsentAsync(Purpose, PrivacyConsentStatus.Granted);
                PlayerPrefs.SetString(Key("updated_at_utc"), "yesterday");

                await provider.RefreshAsync();

                Assert.That(provider.Current.Records[0].Status, Is.EqualTo(PrivacyConsentStatus.Unknown));
            }
        }

        [TestCase(PrivacyConsentStatus.Unknown)]
        [TestCase(PrivacyConsentStatus.NotRequired)]
        public async Task SetConsent_WithNonDecisionStatus_Throws(PrivacyConsentStatus status)
        {
            using (var provider = Create(1))
            {
                await provider.InitializeAsync(Purposes);

                Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => provider.SetConsentAsync(Purpose, status));
            }
        }

        [Test]
        public async Task SetConsent_ForForeignPurpose_Throws()
        {
            using (var provider = Create(1))
            {
                await provider.InitializeAsync(Purposes);

                Assert.ThrowsAsync<ArgumentException>(
                    () => provider.SetConsentAsync("ads", PrivacyConsentStatus.Granted));
            }
        }

        [Test]
        public void Initialize_WithWrongPurposeSet_Throws()
        {
            using (var provider = Create(1))
            {
                var wrong = new List<PrivacyConsentDefinition>
                {
                    new PrivacyConsentDefinition(Purpose),
                    new PrivacyConsentDefinition("ads")
                };

                Assert.ThrowsAsync<InvalidOperationException>(() => provider.InitializeAsync(wrong));
            }
        }

        [Test]
        public async Task SetConsent_RaisesChangedWithNewRecord()
        {
            using (var provider = Create(1))
            {
                await provider.InitializeAsync(Purposes);
                PrivacyConsentProviderSnapshot published = null;
                provider.Changed += snapshot => published = snapshot;

                await provider.SetConsentAsync(Purpose, PrivacyConsentStatus.Granted);

                Assert.That(published, Is.Not.Null);
                Assert.That(published.Records[0].Status, Is.EqualTo(PrivacyConsentStatus.Granted));
            }
        }

        [Test]
        public async Task AfterDispose_OperationsThrowObjectDisposed()
        {
            var provider = Create(1);
            await provider.InitializeAsync(Purposes);
            provider.Dispose();

            Assert.ThrowsAsync<ObjectDisposedException>(() => provider.RefreshAsync());
            Assert.That(provider.Current.IsInitialized, Is.False);
        }

        [Test]
        public void Constructor_RejectsInvalidArguments()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new AppOwnedPrivacyConsentProvider(Purpose, 0, Prefix));
            Assert.Throws<ArgumentException>(() => new AppOwnedPrivacyConsentProvider(Purpose, 1, " "));
        }

        private static AppOwnedPrivacyConsentProvider Create(int policyVersion)
        {
            return new AppOwnedPrivacyConsentProvider(Purpose, policyVersion, Prefix);
        }

        private static string Key(string suffix) => Prefix + "." + Purpose + "." + suffix;

        private static void DeleteKeys()
        {
            PlayerPrefs.DeleteKey(Key("status"));
            PlayerPrefs.DeleteKey(Key("version"));
            PlayerPrefs.DeleteKey(Key("updated_at_utc"));
        }
    }
}
