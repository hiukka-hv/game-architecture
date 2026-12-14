using System;
using System.Collections.Generic;
using UnityArchitect.Systems.Analytics;

namespace UnityArchitect.Platforms.Unity.Analytics.Firebase
{
    internal sealed partial class FirebaseAnalyticsProvider
    {
        public const int MaximumEventNameLength = 40;
        public const int MaximumParameterNameLength = 40;
        public const int MaximumParameterCount = 25;
        public const int MaximumStringValueLength = 100;
        public const int MaximumUserPropertyCount = 25;
        public const int MaximumUserPropertyNameLength = 24;
        public const int MaximumUserPropertyValueLength = 36;
        public const int MaximumUserIdLength = 256;

        public void ValidateEvent(AnalyticsEvent analyticsEvent)
        {
            if (analyticsEvent == null)
            {
                throw new ArgumentNullException(nameof(analyticsEvent));
            }

            ValidateName(
                analyticsEvent.Name,
                MaximumEventNameLength,
                "event");

            if (analyticsEvent.Properties.Count > MaximumParameterCount)
            {
                throw new ArgumentException(
                    $"Firebase Analytics event '{analyticsEvent.Name}' has " +
                    $"{analyticsEvent.Properties.Count} parameters; the " +
                    $"maximum is {MaximumParameterCount}.",
                    nameof(analyticsEvent));
            }

            foreach (KeyValuePair<string, AnalyticsValue> property in
                     analyticsEvent.Properties)
            {
                ValidateName(
                    property.Key,
                    MaximumParameterNameLength,
                    "parameter");

                if (property.Value.TryGetString(out string value) &&
                    value.Length > MaximumStringValueLength)
                {
                    throw new ArgumentException(
                        $"Firebase Analytics parameter '{property.Key}' " +
                        $"exceeds {MaximumStringValueLength} characters.",
                        nameof(analyticsEvent));
                }
            }
        }

        public void ValidateUserProperty(AnalyticsUserProperty property)
        {
            ValidateUserPropertyDefinition(property);
        }

        internal static void ValidateUserPropertyDefinition(
            AnalyticsUserProperty property)
        {
            if (string.Equals(property.Name, AnalyticsUserProperty.UserIdName, StringComparison.Ordinal))
            {
                if (property.HasValue && !IsValidUserId(property.Value.ToString()))
                {
                    throw new ArgumentException(
                        $"Firebase Analytics user id must have between 1 and {MaximumUserIdLength} characters.");
                }

                return;
            }

            ValidateUserPropertyName(property.Name);

            if (!property.HasValue)
            {
                return;
            }

            string value = property.Value.ToString();
            if (string.IsNullOrEmpty(value) ||
                value.Length > MaximumUserPropertyValueLength)
            {
                throw new ArgumentException(
                    $"Firebase Analytics User Property '{property.Name}' " +
                    $"must have a value between 1 and " +
                    $"{MaximumUserPropertyValueLength} characters.");
            }
        }

        private static bool IsValidUserId(string value)
        {
            return !string.IsNullOrEmpty(value) && value.Length <= MaximumUserIdLength;
        }

        private static bool IsUserId(AnalyticsUserProperty property)
        {
            return string.Equals(property.Name, AnalyticsUserProperty.UserIdName, StringComparison.Ordinal);
        }

        internal static AnalyticsUserProperty[] PrepareUserPropertyBatch(IReadOnlyList<AnalyticsUserProperty> properties,
            IEnumerable<string> activeNames)
        {
            if (properties == null)
            {
                throw new ArgumentNullException(nameof(properties));
            }

            var resultingNames = new HashSet<string>(activeNames, StringComparer.Ordinal);
            var inputNames = new HashSet<string>(StringComparer.Ordinal);
            var clears = new List<AnalyticsUserProperty>();
            var sets = new List<AnalyticsUserProperty>();
            int count = properties.Count;
            for (int index = 0; index < count; index++)
            {
                AnalyticsUserProperty property = properties[index];
                ValidateUserPropertyDefinition(property);
                if (!inputNames.Add(property.Name))
                {
                    throw new ArgumentException($"Firebase Analytics User Property '{property.Name}' is duplicated.", nameof(properties));
                }

                bool countsAsProperty = !IsUserId(property);
                if (property.HasValue)
                {
                    if (countsAsProperty)
                    {
                        resultingNames.Add(property.Name);
                    }

                    sets.Add(property);
                }
                else
                {
                    if (countsAsProperty)
                    {
                        resultingNames.Remove(property.Name);
                    }

                    clears.Add(property);
                }
            }

            if (resultingNames.Count > MaximumUserPropertyCount)
            {
                throw new InvalidOperationException(
                    $"Firebase Analytics supports at most {MaximumUserPropertyCount} active User Properties.");
            }

            clears.AddRange(sets);
            return clears.ToArray();
        }

        private static void ValidateName(
            string value,
            int maximumLength,
            string label)
        {
            if (string.IsNullOrWhiteSpace(value) ||
                value.Length > maximumLength ||
                !IsAsciiLetter(value[0]))
            {
                throw new ArgumentException(
                    $"Firebase Analytics {label} name '{value}' must start " +
                    $"with an ASCII letter and contain 1-{maximumLength} " +
                    "characters.");
            }

            for (int index = 1; index < value.Length; index++)
            {
                char character = value[index];

                if (!IsAsciiLetter(character) &&
                    !(character >= '0' && character <= '9') &&
                    character != '_')
                {
                    throw new ArgumentException(
                        $"Firebase Analytics {label} name '{value}' may " +
                        "contain only ASCII letters, digits, and underscores.");
                }
            }

            if (value.StartsWith("firebase_", StringComparison.OrdinalIgnoreCase) ||
                value.StartsWith("google_", StringComparison.OrdinalIgnoreCase) ||
                value.StartsWith("ga_", StringComparison.OrdinalIgnoreCase))
            {
                throw new ArgumentException(
                    $"Firebase Analytics {label} name '{value}' uses a " +
                    "reserved prefix.");
            }
        }

        internal static void ValidateUserPropertyName(string value)
        {
            ValidateName(
                value,
                MaximumUserPropertyNameLength,
                "User Property");

            if (string.Equals(value, "age", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(
                    value,
                    "gender",
                    StringComparison.OrdinalIgnoreCase) ||
                string.Equals(
                    value,
                    "interest",
                    StringComparison.OrdinalIgnoreCase))
            {
                throw new ArgumentException(
                    $"Firebase Analytics User Property name '{value}' is " +
                    "reserved by Google.");
            }
        }

        private static bool IsAsciiLetter(char value)
        {
            return value >= 'A' && value <= 'Z' ||
                   value >= 'a' && value <= 'z';
        }
    }
}
