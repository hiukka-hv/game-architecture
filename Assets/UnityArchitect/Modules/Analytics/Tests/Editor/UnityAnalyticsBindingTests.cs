using System;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Analytics;
using UnityArchitect.Platforms.Unity.Events;

namespace UnityArchitect.Systems.Analytics.Tests
{
    [TestFixture]
    public sealed class UnityAnalyticsBindingTests
    {
        [Test]
        public void VariableBindingPublishesInitialAndChangedValues()
        {
            IntVariable variable = CreateIntVariable(2);
            AnalyticsConfig config = CreateConfig("player_level", variable);

            try
            {
                using var source =
                    new UnityAnalyticsUserPropertySource(config);
                AnalyticsUserProperty changed = default;
                source.Changed += property => changed = property;

                Assert.That(source.Current.Count, Is.EqualTo(1));
                Assert.That(
                    source.Current[0].Value.TryGetInteger(out long initial),
                    Is.True);
                Assert.That(initial, Is.EqualTo(2));

                variable.Value = 7;

                Assert.That(changed.Name, Is.EqualTo("player_level"));
                Assert.That(
                    changed.Value.TryGetInteger(out long current),
                    Is.True);
                Assert.That(current, Is.EqualTo(7));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(config);
                UnityEngine.Object.DestroyImmediate(variable);
            }
        }

        [Test]
        public void EventBridgeForwardsImmutableTypedRequest()
        {
            AnalyticsEventRequestChannel channel =
                ScriptableObject.CreateInstance<
                    AnalyticsEventRequestChannel>();

            try
            {
                using var bridge = new UnityAnalyticsEventBridge(channel);
                AnalyticsEventRequest observed = null;
                bridge.Requested += request => observed = request;
                var request = new TestEvent(3);

                channel.Raise(request);

                Assert.That(observed, Is.SameAs(request));
                Assert.That(
                    observed.Properties["value"].TryGetInteger(
                        out long value),
                    Is.True);
                Assert.That(value, Is.EqualTo(3));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(channel);
            }
        }

        [Test]
        public void InvalidLaterBindingReleasesEarlierSubscriptions()
        {
            IntVariable valid = CreateIntVariable(2);
            FloatVariable invalid = CreateFloatVariable(float.NaN);
            AnalyticsConfig config = CreateConfig(
                new[] { "player_level", "invalid_number" },
                new ScriptableVariableBase[] { valid, invalid });

            try
            {
                Assert.That(valid.SubscriberCount, Is.Zero);
                Assert.Throws<ArgumentOutOfRangeException>(
                    () => new UnityAnalyticsUserPropertySource(config));
                Assert.That(valid.SubscriberCount, Is.Zero);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(config);
                UnityEngine.Object.DestroyImmediate(invalid);
                UnityEngine.Object.DestroyImmediate(valid);
            }
        }

        private static IntVariable CreateIntVariable(int initialValue)
        {
            IntVariable variable =
                ScriptableObject.CreateInstance<IntVariable>();
            var serialized = new SerializedObject(variable);
            serialized.FindProperty("initialValue").intValue = initialValue;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return variable;
        }

        private static FloatVariable CreateFloatVariable(float initialValue)
        {
            FloatVariable variable =
                ScriptableObject.CreateInstance<FloatVariable>();
            var serialized = new SerializedObject(variable);
            serialized.FindProperty("initialValue").floatValue = initialValue;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return variable;
        }

        private static AnalyticsConfig CreateConfig(
            string propertyName,
            ScriptableVariableBase source)
        {
            return CreateConfig(
                new[] { propertyName },
                new[] { source });
        }

        private static AnalyticsConfig CreateConfig(
            string[] propertyNames,
            ScriptableVariableBase[] sources)
        {
            if (propertyNames == null || sources == null ||
                propertyNames.Length != sources.Length)
            {
                throw new ArgumentException(
                    "Property names and Variable sources must match.");
            }

            AnalyticsConfig config =
                ScriptableObject.CreateInstance<AnalyticsConfig>();
            var serialized = new SerializedObject(config);
            SerializedProperty properties =
                serialized.FindProperty("userProperties");
            properties.arraySize = propertyNames.Length;

            for (int index = 0; index < propertyNames.Length; index++)
            {
                SerializedProperty binding =
                    properties.GetArrayElementAtIndex(index);
                binding.FindPropertyRelative("propertyName").stringValue =
                    propertyNames[index];
                binding.FindPropertyRelative("source").objectReferenceValue =
                    sources[index];
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
            return config;
        }

        private sealed class TestEvent : AnalyticsEventRequest
        {
            public TestEvent(int value)
                : base(
                    "test_event",
                    new AnalyticsParameter("value", value))
            {
            }
        }
    }
}
