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
            "Stable purpose id declared in the Privacy Consent catalog.")]
        [SerializeField]
        private string privacyPurposeId =
            AnalyticsOptions.DefaultPrivacyPurposeId;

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

        public string PrivacyPurposeId => privacyPurposeId;
        public int QueueCapacity => queueCapacity;
        public int BatchSize => batchSize;
        public int MaximumPropertiesPerEvent => maximumPropertiesPerEvent;
        public int MaximumStringLength => maximumStringLength;

        public AnalyticsOptions CreateOptions()
        {
            return new AnalyticsOptions(
                privacyPurposeId,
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
