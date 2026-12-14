using System;
using UnityArchitect.Systems.Advertising;

namespace UnityArchitect.Platforms.Unity.Advertising
{
    [AttributeUsage(
        AttributeTargets.Class,
        AllowMultiple = false,
        Inherited = true)]
    public sealed class AdvertisingFormatAttribute : Attribute
    {
        public string Key { get; }
        public string DisplayName { get; }
        public AdvertisingBehavior Behavior { get; }

        public AdvertisingFormatAttribute(string key, string displayName, AdvertisingBehavior behavior)
        {
            Key = AdvertisingFormatDescriptor.RequireKey(key, nameof(key));
            DisplayName = string.IsNullOrWhiteSpace(displayName)
                ? throw new ArgumentException("Advertising format display name cannot be empty.", nameof(displayName))
                : displayName.Trim();

            if (!Enum.IsDefined(typeof(AdvertisingBehavior), behavior))
            {
                throw new ArgumentOutOfRangeException(nameof(behavior));
            }

            Behavior = behavior;
        }
    }
}
