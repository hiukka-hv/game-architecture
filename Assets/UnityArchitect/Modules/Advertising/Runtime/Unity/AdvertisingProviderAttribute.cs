using System;
using UnityArchitect.Systems.Advertising;

namespace UnityArchitect.Platforms.Unity.Advertising
{
    [AttributeUsage(
        AttributeTargets.Class,
        AllowMultiple = false,
        Inherited = false)]
    public sealed class AdvertisingProviderAttribute : Attribute
    {
        public string Key { get; }
        public string DisplayName { get; }

        public AdvertisingProviderAttribute(string key, string displayName)
        {
            Key = AdvertisingFormatDescriptor.RequireKey(key, nameof(key));
            DisplayName = string.IsNullOrWhiteSpace(displayName)
                ? throw new ArgumentException("Advertising provider display name cannot be empty.", nameof(displayName))
                : displayName.Trim();
        }
    }
}
