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
            IReadOnlyDictionary<string, AnalyticsValue> defaultProperties,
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

            Properties = CopyProperties(
                defaultProperties,
                properties,
                options);
            TimestampUtc = timestampUtc.ToUniversalTime();
        }

        internal static IReadOnlyDictionary<string, AnalyticsValue>
            CopyDefaultProperties(
                IReadOnlyDictionary<string, AnalyticsValue> properties,
                AnalyticsOptions options)
        {
            return CopyProperties(properties, null, options);
        }

        private static IReadOnlyDictionary<string, AnalyticsValue>
            CopyProperties(
                IReadOnlyDictionary<string, AnalyticsValue> defaults,
                IReadOnlyDictionary<string, AnalyticsValue> properties,
                AnalyticsOptions options)
        {
            if ((defaults == null || defaults.Count == 0) &&
                (properties == null || properties.Count == 0))
            {
                return EmptyProperties;
            }

            var copy = new Dictionary<string, AnalyticsValue>(
                (defaults?.Count ?? 0) + (properties?.Count ?? 0),
                StringComparer.Ordinal);

            AddProperties(
                copy,
                defaults,
                options,
                overwriteExisting: false);
            AddProperties(
                copy,
                properties,
                options,
                overwriteExisting: true);

            if (copy.Count > options.MaximumPropertiesPerEvent)
            {
                throw new ArgumentException(
                    $"Analytics event has {copy.Count} properties after " +
                    "default properties are applied; " +
                    $"the configured maximum is " +
                    $"{options.MaximumPropertiesPerEvent}.",
                    nameof(properties));
            }

            return new ReadOnlyDictionary<string, AnalyticsValue>(copy);
        }

        private static void AddProperties(
            Dictionary<string, AnalyticsValue> destination,
            IReadOnlyDictionary<string, AnalyticsValue> source,
            AnalyticsOptions options,
            bool overwriteExisting)
        {
            if (source == null || source.Count == 0)
            {
                return;
            }

            var normalizedKeys = new HashSet<string>(
                StringComparer.Ordinal);

            foreach (KeyValuePair<string, AnalyticsValue> pair in source)
            {
                string key = AnalyticsOptions.RequireName(
                    pair.Key,
                    nameof(source),
                    "property name");

                if (key.Length > options.MaximumStringLength)
                {
                    throw new ArgumentException(
                        $"Analytics property name '{key}' exceeds the " +
                        $"configured length of " +
                        $"{options.MaximumStringLength}.",
                        nameof(source));
                }

                pair.Value.Validate(key, options.MaximumStringLength);

                if (!normalizedKeys.Add(key))
                {
                    throw new ArgumentException(
                        $"Analytics property '{key}' is duplicated after " +
                        "normalization.",
                        nameof(source));
                }

                if (overwriteExisting)
                {
                    destination[key] = pair.Value;
                }
                else if (!destination.TryAdd(key, pair.Value))
                {
                    throw new ArgumentException(
                        $"Analytics default property '{key}' is duplicated.",
                        nameof(source));
                }
            }
        }
    }
}
