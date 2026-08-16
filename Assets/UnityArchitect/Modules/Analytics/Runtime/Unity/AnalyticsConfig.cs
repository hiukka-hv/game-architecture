using UnityEngine;
using UnityArchitect.Systems.Analytics;

namespace UnityArchitect.Platforms.Unity.Analytics
{
    [CreateAssetMenu(
        fileName = "AnalyticsConfig",
        menuName = "Unity Architect/Analytics/Config")]
    public sealed class AnalyticsConfig : ScriptableObject
    {
        [Tooltip(
            "Enables provider initialization and event collection. Enabled " +
            "by default and can be disabled per project.")]
        [SerializeField]
        private bool collectionEnabled = true;

        [Min(1)]
        [SerializeField]
        private int queueCapacity =
            AnalyticsOptions.DefaultQueueCapacity;

        [Min(1)]
        [SerializeField]
        private int batchSize = AnalyticsOptions.DefaultBatchSize;

        [Min(0)]
        [SerializeField]
        private int maximumPropertiesPerEvent =
            AnalyticsOptions.DefaultMaximumPropertiesPerEvent;

        [Min(1)]
        [SerializeField]
        private int maximumStringLength =
            AnalyticsOptions.DefaultMaximumStringLength;

        public bool CollectionEnabled => collectionEnabled;
        public int QueueCapacity => queueCapacity;
        public int BatchSize => batchSize;
        public int MaximumPropertiesPerEvent => maximumPropertiesPerEvent;
        public int MaximumStringLength => maximumStringLength;

        public AnalyticsOptions CreateOptions()
        {
            return new AnalyticsOptions(
                collectionEnabled,
                queueCapacity,
                batchSize,
                maximumPropertiesPerEvent,
                maximumStringLength);
        }

        public void Validate()
        {
            _ = CreateOptions();
        }
    }
}
