using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;
using UnityArchitect.Systems.Analytics;

namespace UnityArchitect.Platforms.Unity.Analytics
{
    /// <summary>
    /// Project settings for analytics: collection, queue limits and user property bindings.
    /// </summary>
    [CreateAssetMenu(
        fileName = "AnalyticsConfig",
        menuName = "Unity Architect/Analytics/Config")]
    public sealed class AnalyticsConfig : ScriptableObject
    {
        public const float DefaultFlushIntervalSeconds = 10f;

        [Tooltip(
            "Enables provider initialization and event collection. Enabled " +
            "by default and can be disabled per project.")]
        [SerializeField]
        private bool collectionEnabled = true;

        [Tooltip(
            "NeverAsk collects from the first launch. AlwaysAsk shows the game's consent prompt to every player and " +
            "collects only after consent (it needs a Privacy purpose on the Analytics installer).")]
        [SerializeField]
        private AnalyticsConsentMode consentMode = AnalyticsConsentMode.NeverAsk;

        [Tooltip(
            "Writes each tracked event and its typed payload to the Unity " +
            "Console while running in the Editor. This does not change " +
            "provider delivery or device DebugView settings.")]
        [SerializeField]
        private bool logEventsInEditor;

        [Tooltip(
            "Writes the same entries on devices, in any build, through the " +
            "Logging service; its LogConfig decides what reaches the output.")]
        [FormerlySerializedAs("logEventsInDevelopmentBuilds")]
        [SerializeField]
        private bool logEventsOnDevice;

        [Min(1)]
        [SerializeField]
        private int queueCapacity =
            AnalyticsOptions.DefaultQueueCapacity;

        [Min(1)]
        [SerializeField]
        private int batchSize = AnalyticsOptions.DefaultBatchSize;

        [Tooltip(
            "Seconds between deliveries of events still waiting for a full batch, so providers that stamp the " +
            "time they receive an event see it close to when it happened. 0 sends only on a full batch and " +
            "when the app goes to the background or quits.")]
        [Min(0f)]
        [SerializeField]
        private float flushIntervalSeconds = DefaultFlushIntervalSeconds;

        [Min(0)]
        [SerializeField]
        private int maximumPropertiesPerEvent =
            AnalyticsOptions.DefaultMaximumPropertiesPerEvent;

        [Min(1)]
        [SerializeField]
        private int maximumStringLength =
            AnalyticsOptions.DefaultMaximumStringLength;

        [Tooltip(
            "Optional shared channel for immutable, typed Analytics event " +
            "requests raised by gameplay.")]
        [SerializeField]
        private AnalyticsEventRequestChannel analyticsEventChannel;

        [Tooltip(
            "User Properties synchronized from Scriptable Variable runtime " +
            "values. The latest value wins while the provider is not ready.")]
        [SerializeField]
        private List<AnalyticsUserPropertyBinding> userProperties =
            new List<AnalyticsUserPropertyBinding>();

        [Tooltip(
            "Previous User Property names retained so providers clear values " +
            "that may persist across app sessions.")]
        [SerializeField]
        private List<string> retiredUserPropertyNames =
            new List<string>();

        [Tooltip(
            "Event names dropped when tracked, before validation and delivery, so a game can omit events the " +
            "shell sends (such as ad_request) that its tracking plan does not want.")]
        [SerializeField]
        private List<string> eventsNotSent = new List<string>();

        public bool CollectionEnabled => collectionEnabled;
        public AnalyticsConsentMode ConsentMode => consentMode;
        public bool LogEventsInEditor => logEventsInEditor;
        public bool LogEventsOnDevice => logEventsOnDevice;
        public int QueueCapacity => queueCapacity;
        public int BatchSize => batchSize;
        public float FlushIntervalSeconds => flushIntervalSeconds;
        public int MaximumPropertiesPerEvent => maximumPropertiesPerEvent;
        public int MaximumStringLength => maximumStringLength;
        public AnalyticsEventRequestChannel AnalyticsEventChannel =>
            analyticsEventChannel;
        public IReadOnlyList<AnalyticsUserPropertyBinding> UserProperties =>
            userProperties;
        public IReadOnlyList<string> RetiredUserPropertyNames =>
            retiredUserPropertyNames;
        public IReadOnlyList<string> EventsNotSent => eventsNotSent;
        internal bool HasUserPropertyConfiguration =>
            userProperties.Count > 0 || retiredUserPropertyNames.Count > 0;

        public AnalyticsOptions CreateOptions()
        {
            return new AnalyticsOptions(
                collectionEnabled,
                queueCapacity,
                batchSize,
                maximumPropertiesPerEvent,
                maximumStringLength,
                eventsNotSent);
        }

        public void Validate()
        {
            _ = CreateOptions();

            var names = new HashSet<string>(StringComparer.Ordinal);

            for (int index = 0; index < userProperties.Count; index++)
            {
                AnalyticsUserPropertyBinding binding = userProperties[index]
                    ?? throw new InvalidOperationException(
                        $"Analytics User Property binding at index {index} " +
                        "is missing.");
                binding.Validate();
                ValidatePropertyNameLength(binding.PropertyName);

                if (!names.Add(binding.PropertyName))
                {
                    throw new InvalidOperationException(
                        $"Analytics User Property '{binding.PropertyName}' " +
                        "is duplicated.");
                }
            }

            for (int index = 0;
                 index < retiredUserPropertyNames.Count;
                 index++)
            {
                string name = AnalyticsUserProperty.Clear(
                    retiredUserPropertyNames[index]).Name;

                ValidatePropertyNameLength(name);
                if (!names.Add(name))
                {
                    throw new InvalidOperationException(
                        $"Retired Analytics User Property '{name}' is " +
                        "duplicated or still active.");
                }
            }
        }

        private void ValidatePropertyNameLength(string name)
        {
            if (name.Length > maximumStringLength)
            {
                throw new InvalidOperationException(
                    $"Analytics User Property '{name}' exceeds the configured length of {maximumStringLength}.");
            }
        }

        internal AnalyticsUserPropertyBinding[] CopyUserPropertyBindings()
        {
            return userProperties.ToArray();
        }

        internal string[] CopyRetiredUserPropertyNames()
        {
            var result = new string[retiredUserPropertyNames.Count];
            for (int index = 0; index < result.Length; index++)
            {
                result[index] = retiredUserPropertyNames[index].Trim();
            }

            return result;
        }
    }
}
