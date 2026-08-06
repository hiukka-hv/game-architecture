using System;

namespace UnityArchitect.Systems.Analytics
{
    public sealed class AnalyticsOptions
    {
        public const string DefaultPrivacyPurposeId = "analytics";
        public const int DefaultQueueCapacity = 256;
        public const int DefaultBatchSize = 32;
        public const int DefaultMaximumPropertiesPerEvent = 32;
        public const int DefaultMaximumStringLength = 256;
        public const int MaximumQueueCapacity = 10000;
        public const int MaximumBatchSize = 1000;
        public const int MaximumPropertiesPerEventLimit = 128;
        public const int MaximumStringLengthLimit = 4096;

        public string PrivacyPurposeId { get; }
        public int QueueCapacity { get; }
        public int BatchSize { get; }
        public int MaximumPropertiesPerEvent { get; }
        public int MaximumStringLength { get; }

        public AnalyticsOptions(
            string privacyPurposeId = DefaultPrivacyPurposeId,
            int queueCapacity = DefaultQueueCapacity,
            int batchSize = DefaultBatchSize,
            int maximumPropertiesPerEvent =
                DefaultMaximumPropertiesPerEvent,
            int maximumStringLength = DefaultMaximumStringLength)
        {
            if (queueCapacity <= 0 ||
                queueCapacity > MaximumQueueCapacity)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(queueCapacity),
                    $"Analytics queue capacity must be between 1 and " +
                    $"{MaximumQueueCapacity}.");
            }

            if (batchSize <= 0 ||
                batchSize > queueCapacity ||
                batchSize > MaximumBatchSize)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(batchSize),
                    "Analytics batch size must be positive and cannot " +
                    $"exceed queue capacity or {MaximumBatchSize}.");
            }

            if (maximumPropertiesPerEvent < 0 ||
                maximumPropertiesPerEvent >
                    MaximumPropertiesPerEventLimit)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(maximumPropertiesPerEvent),
                    $"Analytics property count must be between 0 and " +
                    $"{MaximumPropertiesPerEventLimit}.");
            }

            if (maximumStringLength <= 0 ||
                maximumStringLength > MaximumStringLengthLimit)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(maximumStringLength),
                    $"Analytics string length must be between 1 and " +
                    $"{MaximumStringLengthLimit}.");
            }

            PrivacyPurposeId = RequireName(
                privacyPurposeId,
                nameof(privacyPurposeId),
                "privacy purpose id");
            QueueCapacity = queueCapacity;
            BatchSize = batchSize;
            MaximumPropertiesPerEvent = maximumPropertiesPerEvent;
            MaximumStringLength = maximumStringLength;
        }

        internal static string RequireName(
            string value,
            string parameterName,
            string label)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                throw new ArgumentException(
                    $"Analytics {label} cannot be empty.",
                    parameterName);
            }

            return value.Trim();
        }
    }
}
