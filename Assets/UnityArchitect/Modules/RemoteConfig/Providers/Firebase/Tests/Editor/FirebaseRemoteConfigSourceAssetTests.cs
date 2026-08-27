using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Systems.RemoteConfig;

namespace UnityArchitect.Platforms.Unity.RemoteConfig.Firebase.Tests
{
    [TestFixture]
    public sealed class FirebaseRemoteConfigSourceAssetTests
    {
        private FirebaseRemoteConfigSourceAsset _source;

        [SetUp]
        public void SetUp()
        {
            _source = ScriptableObject.CreateInstance<
                FirebaseRemoteConfigSourceAsset>();
        }

        [TearDown]
        public void TearDown()
        {
            UnityEngine.Object.DestroyImmediate(_source);
        }

        [Test]
        public void DefaultPolicyUsesProductionIntervalAndDisplayName()
        {
            Assert.That(
                _source.FetchPolicy,
                Is.EqualTo(FirebaseRemoteConfigFetchPolicy.Production));
            Assert.That(
                _source.MinimumFetchInterval,
                Is.EqualTo(TimeSpan.FromHours(12d)));
            Assert.That(
                _source.DisplayName,
                Is.EqualTo("Firebase Remote Config"));
        }

        [Test]
        public void DevelopmentAndCustomPoliciesExposeExpectedIntervals()
        {
            SetPolicy(FirebaseRemoteConfigFetchPolicy.Development);
            Assert.That(_source.MinimumFetchInterval, Is.EqualTo(TimeSpan.Zero));

            SetPolicy(FirebaseRemoteConfigFetchPolicy.Custom);
            SetFloat("customMinimumFetchIntervalHours", 2.5f);
            Assert.That(
                _source.MinimumFetchInterval,
                Is.EqualTo(TimeSpan.FromHours(2.5d)));
        }

        [Test]
        public void InvalidCustomSettingsFailValidation()
        {
            SetPolicy(FirebaseRemoteConfigFetchPolicy.Custom);
            SetFloat("customMinimumFetchIntervalHours", 169f);
            Assert.Throws<InvalidOperationException>(
                () => _source.Validate(Defaults()));

            SetFloat("customMinimumFetchIntervalHours", 1f);
            SetFloat("fetchTimeoutSeconds", 0f);
            Assert.Throws<InvalidOperationException>(
                () => _source.Validate(Defaults()));
        }

        [Test]
        public void ValidSourceCreatesProviderWithoutStartingFirebase()
        {
            _source.Validate(Defaults());

            IRemoteConfigSource provider =
                _source.CreateSource(Defaults());

            Assert.That(provider, Is.Not.Null);
        }

        private void SetPolicy(FirebaseRemoteConfigFetchPolicy policy)
        {
            var serialized = new SerializedObject(_source);
            serialized.FindProperty("fetchPolicy").enumValueIndex =
                (int)policy;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private void SetFloat(string propertyName, float value)
        {
            var serialized = new SerializedObject(_source);
            serialized.FindProperty(propertyName).floatValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static IReadOnlyDictionary<string, RemoteConfigValue>
            Defaults()
        {
            return new Dictionary<string, RemoteConfigValue>(
                StringComparer.Ordinal)
            {
                ["enabled"] = RemoteConfigValue.FromBoolean(true),
                ["layout"] = RemoteConfigValue.FromJson(
                    "{ \"columns\": 3 }")
            };
        }
    }
}
