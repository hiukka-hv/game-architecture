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

        private static IntVariable CreateIntVariable(int initialValue)
        {
            IntVariable variable =
                ScriptableObject.CreateInstance<IntVariable>();
            var serialized = new SerializedObject(variable);
            serialized.FindProperty("initialValue").intValue = initialValue;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return variable;
        }

        private static AnalyticsConfig CreateConfig(
            string propertyName,
            ScriptableVariableBase source)
        {
            AnalyticsConfig config =
                ScriptableObject.CreateInstance<AnalyticsConfig>();
            var serialized = new SerializedObject(config);
            SerializedProperty properties =
                serialized.FindProperty("userProperties");
            properties.arraySize = 1;
            SerializedProperty binding =
                properties.GetArrayElementAtIndex(0);
            binding.FindPropertyRelative("propertyName").stringValue =
                propertyName;
            binding.FindPropertyRelative("source").objectReferenceValue =
                source;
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
