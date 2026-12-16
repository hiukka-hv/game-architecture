using System;
using System.Collections.Generic;
using System.Linq;

namespace UnityArchitect.Systems.Analytics
{
    /// <summary>
    /// Validated limits and defaults for the analytics service.
    /// </summary>
    public sealed class AnalyticsOptions
    {
        public const int DefaultQueueCapacity = 256;
        public const int DefaultBatchSize = 1;
        public const int DefaultMaximumPropertiesPerEvent = 32;
        public const int DefaultMaximumStringLength = 256;
        public const int MaximumQueueCapacity = 10000;
        public const int MaximumBatchSize = 1000;
        public const int MaximumPropertiesPerEventLimit = 128;
        public const int MaximumStringLengthLimit = 4096;

        public bool CollectionEnabled { get; }
        public int QueueCapacity { get; }
        public int BatchSize { get; }
        public int MaximumPropertiesPerEvent { get; }
        public int MaximumStringLength { get; }

        /// <summary>Event names that are discarded when tracked, such as events another tracking plan omits.</summary>
        public IReadOnlyCollection<string> EventsNotSent => _eventsNotSent;

        private readonly HashSet<string> _eventsNotSent;

        public AnalyticsOptions(
            bool collectionEnabled = true,
            int queueCapacity = DefaultQueueCapacity,
            int batchSize = DefaultBatchSize,
            int maximumPropertiesPerEvent =
                DefaultMaximumPropertiesPerEvent,
            int maximumStringLength = DefaultMaximumStringLength,
            IEnumerable<string> eventsNotSent = null)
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

            CollectionEnabled = collectionEnabled;
            QueueCapacity = queueCapacity;
            BatchSize = batchSize;
            MaximumPropertiesPerEvent = maximumPropertiesPerEvent;
            MaximumStringLength = maximumStringLength;
            _eventsNotSent = new HashSet<string>(
                (eventsNotSent ?? Enumerable.Empty<string>()).Select(name =>
                    RequireName(name, nameof(eventsNotSent), "event not sent")),
                StringComparer.Ordinal);
        }

        /// <summary>Whether an event with this name is delivered, rather than listed in <see cref="EventsNotSent"/>.</summary>
        public bool Sends(string eventName) => eventName == null || !_eventsNotSent.Contains(eventName);

        internal static string RequireName(string value, string parameterName, string label)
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
