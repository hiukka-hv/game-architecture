using System;
using NUnit.Framework;
using UnityArchitect.Platforms.Unity.Authentication;
using UnityArchitect.Systems.Authentication;

namespace UnityArchitect.Authentication.Tests
{
    public sealed class UnityAuthenticationSessionStoreTests
    {
        private string _project;
        private UnityAuthenticationSessionStore _store;

        [SetUp]
        public void SetUp()
        {
            _project = Guid.NewGuid().ToString("N");
            _store = new UnityAuthenticationSessionStore(_project, "sandbox", "default");
        }

        [TearDown]
        public void TearDown() => _store.Clear();

        [Test]
        public void Load_WhenStoreRecreated_RetainsOnlyIdentityAndExplicitClearRemovesIt()
        {
            PlayerAuthenticationSession original = new PlayerAuthenticationSession("ugs/" + _project,
                "environment", "subject", "test.provider");
            _store.Save(original);
            UnityAuthenticationSessionStore recreated =
                new UnityAuthenticationSessionStore(_project, "sandbox", "default");
            PlayerAuthenticationSession saved = recreated.Load();
            Assert.That(saved.Authority, Is.EqualTo(original.Authority));
            Assert.That(saved.EnvironmentId, Is.EqualTo(original.EnvironmentId));
            Assert.That(saved.SubjectId, Is.EqualTo(original.SubjectId));
            Assert.That(saved.ProviderId, Is.EqualTo(original.ProviderId));
            recreated.Clear();
            Assert.That(_store.Load(), Is.Null);
        }

        [TestCase("invalid json")]
        [TestCase("{\"Version\":2}")]
        [TestCase("{\"Version\":1,\"Authority\":\"ugs/test\"}")]
        public void Load_WhenReceiptMalformed_DoesNotPublishIdentity(string json)
        {
            string key = (string)typeof(UnityAuthenticationSessionStore)
                .GetField("_key", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                .GetValue(_store);
            UnityEngine.PlayerPrefs.SetString(key, json);
            Assert.That(_store.Load(), Is.Null);
        }

        [TestCase("project")]
        [TestCase("environment")]
        [TestCase("profile")]
        public void Load_WhenSdkContextDiffers_DoesNotReuseOtherContext(string difference)
        {
            _store.Save(new PlayerAuthenticationSession("ugs/" + _project, "environment", "A", "test.provider"));
            UnityAuthenticationSessionStore other = new UnityAuthenticationSessionStore(
                difference == "project" ? _project + "other" : _project,
                difference == "environment" ? "production" : "sandbox",
                difference == "profile" ? "other" : "default");
            Assert.That(other.Load(), Is.Null);
            Assert.That(_store.Load().SubjectId, Is.EqualTo("A"));
        }
    }
}
