using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityArchitect.Platforms.Unity.Analytics;
using UnityArchitect.Platforms.Unity.Events;
using UnityArchitect.Systems.Logging;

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

        [Test]
        public void EventBridge_Disposed_StopsForwarding()
        {
            var channel = ScriptableObject.CreateInstance<AnalyticsEventRequestChannel>();
            try
            {
                using var bridge = new UnityAnalyticsEventBridge(channel);
                int requests = 0;
                bridge.Requested += _ => requests++;
                bridge.Dispose();
                bridge.Dispose();
                channel.Raise(new TestEvent(3));
                Assert.That(requests, Is.Zero);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(channel);
            }
        }

        [Test]
        public void PropertySource_Disposed_ReleasesSubscription()
        {
            IntVariable variable = CreateIntVariable(2);
            AnalyticsConfig config = CreateConfig("level", variable);
            try
            {
                using var source = new UnityAnalyticsUserPropertySource(config);
                int changes = 0;
                source.Changed += _ => changes++;
                source.Dispose();
                source.Dispose();
                variable.Value = 3;
                Assert.That(changes, Is.Zero);
                Assert.That(variable.SubscriberCount, Is.Zero);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(config);
                UnityEngine.Object.DestroyImmediate(variable);
            }
        }

        [Test]
        public void EditorConsoleLoggingIsOptInAndSerialized()
        {
            AnalyticsConfig config =
                ScriptableObject.CreateInstance<AnalyticsConfig>();

            try
            {
                Assert.That(config.LogEventsInEditor, Is.False);

                var serialized = new SerializedObject(config);
                serialized.FindProperty("logEventsInEditor").boolValue = true;
                serialized.ApplyModifiedPropertiesWithoutUndo();

                Assert.That(config.LogEventsInEditor, Is.True);
                Assert.That(config.LogEventsInDevelopmentBuilds, Is.False);

                serialized.FindProperty("logEventsInDevelopmentBuilds").boolValue = true;
                serialized.ApplyModifiedPropertiesWithoutUndo();

                Assert.That(config.LogEventsInDevelopmentBuilds, Is.True);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(config);
            }
        }

        [Test]
        public void ConsoleObserverWritesOneTypedPayloadEntry()
        {
            var analyticsEvent = new AnalyticsEvent(
                1,
                "store_opened",
                new Dictionary<string, AnalyticsValue>
                {
                    ["price"] = AnalyticsValue.FromNumber(2.5d),
                    ["player_name"] = AnalyticsValue.FromString("A\nB"),
                    ["level"] = AnalyticsValue.FromInteger(7),
                    ["is_vip"] = AnalyticsValue.FromBoolean(true)
                },
                null,
                DateTimeOffset.UtcNow,
                new AnalyticsOptions());
            const string Expected =
                "[UA][Analytics][Accepted] store_opened\n" +
                "  is_vip = bool(true)\n" +
                "  level = integer(7)\n" +
                "  player_name = string(\"A\\nB\")\n" +
                "  price = number(2.5)\n" +
                "  pending_events = 3";
            LogAssert.Expect(LogType.Log, Expected);

            new AnalyticsConsoleEventObserver().Observe(
                analyticsEvent,
                new AnalyticsTrackResult(
                    AnalyticsTrackStatus.Accepted,
                    3));
        }

        [Test]
        public void ConsoleObserverWritesThroughTheLogServiceUnderTheAnalyticsSource()
        {
            var logging = new RecordingLogService();
            var analyticsEvent = new AnalyticsEvent(
                1,
                "store_opened",
                new Dictionary<string, AnalyticsValue>(),
                null,
                DateTimeOffset.UtcNow,
                new AnalyticsOptions());

            var observer = new AnalyticsConsoleEventObserver(logging);
            observer.Observe(analyticsEvent, new AnalyticsTrackResult(AnalyticsTrackStatus.Accepted, 0));
            observer.Observe(analyticsEvent, new AnalyticsTrackResult(AnalyticsTrackStatus.DroppedQueueFull, 0));
            observer.Observe(AnalyticsUserProperty.Set("current_level_n", AnalyticsValue.FromInteger(13)));
            observer.Observe(AnalyticsUserProperty.Clear("balance_coin"));

            Assert.That(logging.Source, Is.EqualTo("Analytics"));
            Assert.That(logging.Entries, Is.EqualTo(new[]
            {
                "Information [Accepted] store_opened\n  pending_events = 0",
                "Warning [DroppedQueueFull] store_opened\n  pending_events = 0",
                "Information [UserProperty] current_level_n = integer(13)",
                "Information [UserProperty] balance_coin = cleared"
            }));
            LogAssert.NoUnexpectedReceived();
        }

        private sealed class RecordingLogService : ILogService
        {
            public string Source { get; private set; }
            public List<string> Entries { get; } = new List<string>();

            public ILogService ForSource(string source)
            {
                Source = source;
                return this;
            }

            public bool IsEnabled(LogLevel level) => true;

            public void Log(LogLevel level, string message) => Entries.Add(level + " " + message);

            public void Log(LogLevel level, string message, Exception exception) => Log(level, message);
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
