using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace UnityArchitect.Systems.Analytics
{
    public sealed class AnalyticsEvent
    {
        private static readonly IReadOnlyDictionary<
            string,
            AnalyticsValue> EmptyProperties =
            new ReadOnlyDictionary<string, AnalyticsValue>(
                new Dictionary<string, AnalyticsValue>(
                    StringComparer.Ordinal));

        public string Name { get; }
        public IReadOnlyDictionary<string, AnalyticsValue> Properties { get; }
        public DateTimeOffset TimestampUtc { get; }

        internal long Sequence { get; }

        internal AnalyticsEvent(
            long sequence,
            string name,
            IReadOnlyDictionary<string, AnalyticsValue> properties,
            DateTimeOffset timestampUtc,
            AnalyticsOptions options)
        {
            if (sequence <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(sequence));
            }

            if (options == null)
            {
                throw new ArgumentNullException(nameof(options));
            }

            Sequence = sequence;
            Name = AnalyticsOptions.RequireName(
                name,
                nameof(name),
                "event name");

            if (Name.Length > options.MaximumStringLength)
            {
                throw new ArgumentException(
                    $"Analytics event name exceeds the configured length " +
                    $"of {options.MaximumStringLength}.",
                    nameof(name));
            }

            Properties = CopyProperties(properties, options);
            TimestampUtc = timestampUtc.ToUniversalTime();
        }

        private static IReadOnlyDictionary<string, AnalyticsValue>
            CopyProperties(
                IReadOnlyDictionary<string, AnalyticsValue> properties,
                AnalyticsOptions options)
        {
            if (properties == null || properties.Count == 0)
            {
                return EmptyProperties;
            }

            if (properties.Count > options.MaximumPropertiesPerEvent)
            {
                throw new ArgumentException(
                    $"Analytics event has {properties.Count} properties; " +
                    $"the configured maximum is " +
                    $"{options.MaximumPropertiesPerEvent}.",
                    nameof(properties));
            }

            var copy = new Dictionary<string, AnalyticsValue>(
                properties.Count,
                StringComparer.Ordinal);

            foreach (KeyValuePair<string, AnalyticsValue> pair in properties)
            {
                string key = AnalyticsOptions.RequireName(
                    pair.Key,
                    nameof(properties),
                    "property name");

                if (key.Length > options.MaximumStringLength)
                {
                    throw new ArgumentException(
                        $"Analytics property name '{key}' exceeds the " +
                        $"configured length of " +
                        $"{options.MaximumStringLength}.",
                        nameof(properties));
                }

                pair.Value.Validate(key, options.MaximumStringLength);

                if (!copy.TryAdd(key, pair.Value))
                {
                    throw new ArgumentException(
                        $"Analytics property '{key}' is duplicated after " +
                        "normalization.",
                        nameof(properties));
                }
            }

            return new ReadOnlyDictionary<string, AnalyticsValue>(copy);
        }
    }
}
