using System;
using System.Collections.Generic;
using Game.Persistent;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Game.Identity.Tests
{
    public sealed class GameLoginProviderConfigTests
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
        public void Validate_WhenNewAsset_HasNoImplicitLoginChoices()
        {
            Assert.DoesNotThrow(() => _config.Validate());
            Assert.That(_config.CaptureEnabledIds("editor"), Is.Empty);
            Assert.That(_config.CaptureEnabledIds("android"), Is.Empty);
        }

        [Test]
        public void CaptureEnabledIds_WhenSerializedRoundTrip_PreservesPerHostOrderAndFlags()
        {
            JsonUtility.FromJsonOverwrite("{\"hosts\":[" +
                "{\"id\":\"android\",\"providers\":[{\"id\":\"facebook\",\"isEnabled\":true}," +
                "{\"id\":\"unused\",\"isEnabled\":false},{\"id\":\"google\",\"isEnabled\":true}]}," +
                "{\"id\":\"ios\",\"providers\":[{\"id\":\"google\",\"isEnabled\":true}," +
                "{\"id\":\"facebook\",\"isEnabled\":true}]}]}", _config);
            GameLoginProviderConfig restored = ScriptableObject.CreateInstance<GameLoginProviderConfig>();
            try
            {
                JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(_config), restored);
                Assert.That(restored.CaptureEnabledIds("android"), Is.EqualTo(new[] { "facebook", "google" }));
                Assert.That(restored.CaptureEnabledIds("ios"), Is.EqualTo(new[] { "google", "facebook" }));
                Assert.That(restored.CaptureEnabledIds("editor"), Is.Empty);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(restored);
            }
        }

        [Test]
        public void CaptureEnabledIds_WhenAssetChanges_PreservesPreviouslyCapturedList()
        {
            JsonUtility.FromJsonOverwrite("{\"hosts\":[{\"id\":\"editor\",\"providers\":[" +
                "{\"id\":\"google\",\"isEnabled\":true}]}]}", _config);
            IReadOnlyList<string> captured = _config.CaptureEnabledIds("editor");
            JsonUtility.FromJsonOverwrite("{\"hosts\":[]}", _config);
            Assert.That(captured, Is.EqualTo(new[] { "google" }));
            Assert.That(_config.CaptureEnabledIds("editor"), Is.Empty);
            Assert.Throws<NotSupportedException>(() => ((IList<string>)captured).Add("facebook"));
        }

        [Test]
        public void Validate_WhenAuthoredThroughSerializedProperties_UsesDefaultInspectorFields()
        {
            using (SerializedObject serialized = new SerializedObject(_config))
            {
                SerializedProperty hosts = serialized.FindProperty("hosts");
                hosts.arraySize = 1;
                SerializedProperty host = hosts.GetArrayElementAtIndex(0);
                host.FindPropertyRelative("id").stringValue = "editor";
                SerializedProperty providers = host.FindPropertyRelative("providers");
                providers.arraySize = 1;
                SerializedProperty provider = providers.GetArrayElementAtIndex(0);
                provider.FindPropertyRelative("id").stringValue = "example.browser";
                provider.FindPropertyRelative("isEnabled").boolValue = true;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }
            Assert.DoesNotThrow(() => _config.Validate());
            Assert.That(_config.CaptureEnabledIds("editor"), Is.EqualTo(new[] { "example.browser" }));
        }

        [TestCase("")]
        [TestCase("Android")]
        [TestCase(" android")]
        [TestCase("android ")]
        [TestCase("a..b")]
        [TestCase("a.")]
        [TestCase(".a")]
        [TestCase("1host")]
        [TestCase("a/host")]
        public void Validate_WhenHostIdIsMalformed_RejectsWithoutNormalizing(string id)
        {
            JsonUtility.FromJsonOverwrite("{\"hosts\":[{\"id\":\"" + id + "\",\"providers\":[]}]}", _config);
            Assert.Throws<ArgumentException>(() => _config.Validate());
        }

        [TestCase("")]
        [TestCase("Google")]
        [TestCase("google ")]
        [TestCase("google..signin")]
        [TestCase("google/signin")]
        public void Validate_WhenDisabledProviderIdIsMalformed_RejectsTypo(string id)
        {
            JsonUtility.FromJsonOverwrite("{\"hosts\":[{\"id\":\"editor\",\"providers\":[" +
                "{\"id\":\"" + id + "\",\"isEnabled\":false}]}]}", _config);
            Assert.Throws<ArgumentException>(() => _config.Validate());
        }

        [Test]
        public void Validate_WhenHostRepeats_RejectsAmbiguousConfiguration()
        {
            JsonUtility.FromJsonOverwrite("{\"hosts\":[{\"id\":\"editor\",\"providers\":[]}," +
                "{\"id\":\"editor\",\"providers\":[]}]}", _config);
            InvalidOperationException error = Assert.Throws<InvalidOperationException>(() => _config.Validate());
            Assert.That(error.Message, Does.Contain("editor").And.Contain("twice"));
        }

        [TestCase(true)]
        [TestCase(false)]
        public void Validate_WhenProviderRepeatsWithinHost_RejectsEvenIfDisabled(bool isEnabled)
        {
            JsonUtility.FromJsonOverwrite("{\"hosts\":[{\"id\":\"editor\",\"providers\":[" +
                "{\"id\":\"google\",\"isEnabled\":true},{\"id\":\"google\",\"isEnabled\":" +
                (isEnabled ? "true" : "false") + "}]}]}", _config);
            InvalidOperationException error = Assert.Throws<InvalidOperationException>(() => _config.Validate());
            Assert.That(error.Message, Does.Contain("google").And.Contain("editor"));
        }
    }
}
