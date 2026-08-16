using System;

namespace UnityArchitect.Systems.Advertising
{
    public sealed class AdvertisingFormatDescriptor
    {
        public string Key { get; }
        public string DisplayName { get; }
        public AdvertisingBehavior Behavior { get; }

        public AdvertisingFormatDescriptor(
            string key,
            string displayName,
            AdvertisingBehavior behavior)
        {
            Key = RequireKey(key);
            DisplayName = string.IsNullOrWhiteSpace(displayName)
                ? throw new ArgumentException(
                    "Advertising format display name cannot be empty.",
                    nameof(displayName))
                : displayName.Trim();

            if (!Enum.IsDefined(typeof(AdvertisingBehavior), behavior))
            {
                throw new ArgumentOutOfRangeException(nameof(behavior));
            }

            Behavior = behavior;
        }

        public static string RequireKey(
            string value,
            string parameterName = "formatKey")
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                throw new ArgumentException(
                    "Advertising format key cannot be empty.",
                    parameterName);
            }

            string normalized = value.Trim();

            for (int index = 0; index < normalized.Length; index++)
            {
                if (char.IsWhiteSpace(normalized[index]))
                {
                    throw new ArgumentException(
                        "Advertising format key cannot contain whitespace.",
                        parameterName);
                }
            }

            return normalized;
        }
    }
}
