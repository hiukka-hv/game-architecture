using System;
using System.Collections.Generic;
using Game.Persistent;
using NUnit.Framework;
using UnityEngine;
using Catalog = Game.Persistent.GameLoginProviderCatalog;
using Selection = Game.Persistent.GameLoginProviderSelection;

namespace Game.Identity.Tests
{
    public sealed class GameLoginProviderSelectionTests
    {
        private GameLoginProviderConfig _config;

        [SetUp]
        public void SetUp()
        {
            _config = ScriptableObject.CreateInstance<GameLoginProviderConfig>();
        }

        [TearDown]
        public void TearDown()
        {
            UnityEngine.Object.DestroyImmediate(_config);
        }

        [Test]
        public void Create_WhenProvidersEnabledForMultiplePlatforms_UsesExplicitOrderForEachHost()
        {
            Configure("{\"id\":\"android\",\"providers\":[" + Entry("facebook") + "," + Entry("google") + "]}," +
                "{\"id\":\"ios\",\"providers\":[" + Entry("google") + "," + Entry("facebook") + "]}," +
                "{\"id\":\"editor\",\"providers\":[" + Entry("google") + "]}");
            Catalog catalog = new Catalog(new[]
            {
                Provider("google", "android", "ios", "editor"), Provider("facebook", "android", "ios")
            });
            Selection android = Selection.Create(_config, catalog, "android", Ready);
            Selection ios = Selection.Create(_config, catalog, "ios", Ready);
            Selection editor = Selection.Create(_config, catalog, "editor", Ready);
            Assert.That(Ids(android), Is.EqualTo(new[] { "facebook", "google" }));
            Assert.That(Ids(ios), Is.EqualTo(new[] { "google", "facebook" }));
            Assert.That(Ids(editor), Is.EqualTo(new[] { "google" }));
            Assert.That(android.Choices[0].CanSignIn, Is.True);
        }

        [Test]
        public void Create_WhenNewProviderAndHostAreRegistered_ExtendsWithoutChangingSelectionCode()
        {
            Configure("{\"id\":\"future.console\",\"providers\":[" + Entry("studio.account2") + "]}");
            Catalog catalog = new Catalog(new[] { Provider("studio.account2", "future.console") });
            Selection result = Selection.Create(_config, catalog, "future.console", Ready);
            Assert.That(Ids(result), Is.EqualTo(new[] { "studio.account2" }));
            Assert.That(result.Choices[0].DisplayName, Is.EqualTo("studio.account2 login"));
        }

        [Test]
        public void Create_WhenLaterProviderIsMissing_RejectsWholeSelectionBeforeReadinessQueries()
        {
            Configure("{\"id\":\"editor\",\"providers\":[" + Entry("google") + "," + Entry("missing") + "]}");
            int queries = 0;
            InvalidOperationException error = Assert.Throws<InvalidOperationException>(() => Selection.Create(
                _config, new Catalog(new[] { Provider("google", "editor") }), "editor", provider =>
                {
                    queries++;
                    return Ready(provider);
                }));
            Assert.That(queries, Is.Zero);
            Assert.That(error.Message, Does.Contain("missing").And.Contain("editor"));
        }

        [Test]
        public void Create_WhenEnabledProviderDoesNotSupportHost_ReportsConfigurationError()
        {
            Configure("{\"id\":\"editor\",\"providers\":[" + Entry("google.play.games") + "]}");
            InvalidOperationException error = Assert.Throws<InvalidOperationException>(() => Selection.Create(
                _config, new Catalog(new[] { Provider("google.play.games", "android") }), "editor",
                provider => throw new AssertionException("Readiness must not be queried for unsupported hosts.")));
            Assert.That(error.Message, Does.Contain("google.play.games").And.Contain("editor"));
        }

        [Test]
        public void Create_WhenDisabledOrOtherHostProviderIsNotInstalled_DoesNotRequireItsSdk()
        {
            Configure("{\"id\":\"android\",\"providers\":[" + Entry("facebook", false) + "," +
                Entry("google") + "]},{\"id\":\"ios\",\"providers\":[" + Entry("apple.game.center") + "]}");
            Catalog catalog = new Catalog(new[] { Provider("google", "android") });
            Assert.That(Ids(Selection.Create(_config, catalog, "android", Ready)), Is.EqualTo(new[] { "google" }));
            Assert.Throws<InvalidOperationException>(() => Selection.Create(_config, catalog, "ios", Ready));
        }

        [Test]
        public void Create_WhenProviderUnavailable_PreservesChoiceAndReasonWithoutGuestFallback()
        {
            Configure("{\"id\":\"editor\",\"providers\":[" + Entry("google") + "," + Entry("facebook") + "]}");
            Catalog catalog = new Catalog(new[] { Provider("google", "editor"), Provider("facebook", "editor") });
            Selection result = Selection.Create(_config, catalog, "editor", provider =>
                provider.Id == "google" ?
                    new Selection.Availability(Selection.State.MissingConfiguration, "Configure the client ID.") :
                    new Selection.Availability(Selection.State.Unavailable, "The browser callback is unavailable."));
            Assert.That(Ids(result), Is.EqualTo(new[] { "google", "facebook" }));
            Assert.That(result.Choices[0].CanSignIn, Is.False);
            Assert.That(result.Choices[1].CanSignIn, Is.False);
            Assert.That(result.Choices[0].Availability.Reason, Is.EqualTo("Configure the client ID."));
            Assert.That(result.Choices[1].Availability.Status, Is.EqualTo(Selection.State.Unavailable));
        }

        [Test]
        public void Create_WhenReadinessOrAssetChanges_RequiresNewSnapshotAndPreservesOldOne()
        {
            Configure("{\"id\":\"editor\",\"providers\":[" + Entry("google") + "]}");
            Catalog catalog = new Catalog(new[] { Provider("google", "editor") });
            Selection before = Selection.Create(_config, catalog, "editor", Ready);
            Selection after = Selection.Create(_config, catalog, "editor", provider =>
                new Selection.Availability(Selection.State.Unavailable, "Currently unavailable."));
            Configure("");
            Assert.That(before.Choices[0].CanSignIn, Is.True);
            Assert.That(after.Choices[0].CanSignIn, Is.False);
            Assert.That(Selection.Create(_config, catalog, "editor", Ready).Choices, Is.Empty);
            Assert.Throws<NotSupportedException>(() => ((IList<Selection.Choice>)before.Choices).Clear());
        }

        [Test]
        public void Create_WhenConfigIsMissingOrHostUnconfigured_ReturnsEmptyWithoutQueryingProvider()
        {
            Catalog catalog = new Catalog(new[] { Provider("google", "editor") });
            Selection missing = Selection.Create(null, catalog, "editor",
                provider => throw new AssertionException("Missing config must not query readiness."));
            Selection unconfigured = Selection.Create(_config, catalog, "android",
                provider => throw new AssertionException("Unconfigured host must not query readiness."));
            Assert.That(missing.Choices, Is.Empty);
            Assert.That(unconfigured.Choices, Is.Empty);
        }

        [Test]
        public void Create_WhenReadinessReturnsNullOrThrows_NeverInventsReadyStatus()
        {
            Configure("{\"id\":\"editor\",\"providers\":[" + Entry("google") + "]}");
            Catalog catalog = new Catalog(new[] { Provider("google", "editor") });
            Assert.Throws<InvalidOperationException>(() => Selection.Create(_config, catalog, "editor", p => null));
            Assert.Throws<InvalidOperationException>(() => Selection.Create(_config, catalog, "editor",
                p => throw new InvalidOperationException("Synthetic readiness failure.")));
        }

        [TestCase(RuntimePlatform.Android)]
        [TestCase(RuntimePlatform.IPhonePlayer)]
        [TestCase(RuntimePlatform.WindowsPlayer)]
        [TestCase(RuntimePlatform.OSXEditor)]
        public void ResolveHost_WhenRunningInEditor_IgnoresPlayerTarget(RuntimePlatform platform)
        {
            Assert.That(Selection.ResolveHost(true, platform), Is.EqualTo("editor"));
            Assert.That(Selection.CurrentHostId, Is.EqualTo("editor"));
        }

        [TestCase(RuntimePlatform.Android, "android")]
        [TestCase(RuntimePlatform.IPhonePlayer, "ios")]
        [TestCase(RuntimePlatform.WindowsPlayer, "windows")]
        [TestCase(RuntimePlatform.OSXPlayer, "macos")]
        [TestCase(RuntimePlatform.LinuxPlayer, "linux")]
        [TestCase(RuntimePlatform.WebGLPlayer, "webgl")]
        public void ResolveHost_WhenRunningPlayer_UsesExecutionPlatform(RuntimePlatform platform, string expected)
        {
            Assert.That(Selection.ResolveHost(false, platform), Is.EqualTo(expected));
        }

        [Test]
        public void ResolveHost_WhenUnsupported_RequiresExplicitMappingInsteadOfDefaultProvider()
        {
            Assert.Throws<NotSupportedException>(() => Selection.ResolveHost(false, (RuntimePlatform)9999));
        }

        [Test]
        public void Constructor_WhenCatalogInputsChange_DoesNotChangeRegisteredProvidersOrHosts()
        {
            string[] hosts = { "editor" };
            Catalog.Provider descriptor = new Catalog.Provider("google", "Google", hosts);
            List<Catalog.Provider> registrations = new List<Catalog.Provider> { descriptor };
            Catalog catalog = new Catalog(registrations);
            hosts[0] = "android";
            registrations.Clear();
            Configure("{\"id\":\"editor\",\"providers\":[" + Entry("google") + "]}");
            Assert.That(Ids(Selection.Create(_config, catalog, "editor", Ready)), Is.EqualTo(new[] { "google" }));
            Assert.That(descriptor.Supports("android"), Is.False);
        }

        [Test]
        public void Constructor_WhenCatalogDuplicatesOrContainsNull_RejectsAmbiguousRegistration()
        {
            Catalog.Provider provider = Provider("google", "editor");
            Assert.Throws<ArgumentException>(() => new Catalog(new[] { provider, provider }));
            Assert.Throws<ArgumentException>(() => new Catalog(new Catalog.Provider[] { null }));
            Assert.Throws<ArgumentNullException>(() => new Catalog(null));
            Assert.Throws<ArgumentException>(() => Provider("google", "editor", "editor"));
            Assert.Throws<ArgumentException>(() => Provider("google"));
        }

        [TestCase("")]
        [TestCase("Google")]
        [TestCase("google..signin")]
        [TestCase("google ")]
        public void Constructor_WhenProviderRegistrationIdIsInvalid_Rejects(string id)
        {
            Assert.Throws<ArgumentException>(() => Provider(id, "editor"));
        }

        [Test]
        public void Constructor_WhenAvailabilityReasonContradictsState_Rejects()
        {
            Assert.Throws<ArgumentException>(() => new Selection.Availability(Selection.State.Ready, "Not ready."));
            Assert.Throws<ArgumentException>(() => new Selection.Availability(Selection.State.Unavailable));
            Assert.Throws<ArgumentException>(() =>
                new Selection.Availability(Selection.State.MissingConfiguration, " "));
            Assert.Throws<ArgumentOutOfRangeException>(() => new Selection.Availability((Selection.State)99));
        }

        private void Configure(string hosts)
        {
            JsonUtility.FromJsonOverwrite("{\"hosts\":[" + hosts + "]}", _config);
        }

        private static string Entry(string id, bool isEnabled = true)
        {
            return "{\"id\":\"" + id + "\",\"isEnabled\":" + (isEnabled ? "true" : "false") + "}";
        }

        private static Catalog.Provider Provider(string id, params string[] hosts)
        {
            return new Catalog.Provider(id, id + " login", hosts);
        }

        private static Selection.Availability Ready(Catalog.Provider provider)
        {
            return new Selection.Availability(Selection.State.Ready);
        }

        private static string[] Ids(Selection selection)
        {
            string[] result = new string[selection.Choices.Count];
            for (int index = 0; index < result.Length; index++)
            {
                result[index] = selection.Choices[index].ProviderId;
            }
            return result;
        }
    }
}
