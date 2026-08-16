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
            Key = AdvertisingFormatDescriptor.RequireKey(
                key,
                nameof(key));
            DisplayName = string.IsNullOrWhiteSpace(displayName)
                ? throw new ArgumentException(
                    "Advertising provider display name cannot be empty.",
                    nameof(displayName))
                : displayName.Trim();
        }
    }

    [AttributeUsage(
        AttributeTargets.Class,
        AllowMultiple = false,
        Inherited = false)]
    public sealed class AdvertisingProviderAdAttribute : Attribute
    {
        public Type ProviderType { get; }

        public AdvertisingProviderAdAttribute(Type providerType)
        {
            if (providerType == null ||
                !typeof(UnityAdvertisingProviderFactoryAsset)
                    .IsAssignableFrom(providerType) ||
                providerType.IsAbstract)
            {
                throw new ArgumentException(
                    "Advertising provider ad type requires a concrete Unity advertising provider factory type.",
                    nameof(providerType));
            }

            ProviderType = providerType;
        }
    }

    [AttributeUsage(
        AttributeTargets.Class,
        AllowMultiple = false,
        Inherited = true)]
    public sealed class AdvertisingFormatAttribute : Attribute
    {
        public string Key { get; }
        public string DisplayName { get; }
        public AdvertisingBehavior Behavior { get; }

        public AdvertisingFormatAttribute(
            string key,
            string displayName,
            AdvertisingBehavior behavior)
        {
            Key = AdvertisingFormatDescriptor.RequireKey(
                key,
                nameof(key));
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
    }

    public static class AdvertisingAdMetadata
    {
        public static AdvertisingProviderAttribute GetProvider(Type type)
        {
            return type == null
                ? null
                : Attribute.GetCustomAttribute(
                    type,
                    typeof(AdvertisingProviderAttribute),
                    false) as AdvertisingProviderAttribute;
        }

        public static AdvertisingProviderAdAttribute GetProviderAd(Type type)
        {
            return type == null
                ? null
                : Attribute.GetCustomAttribute(
                    type,
                    typeof(AdvertisingProviderAdAttribute),
                    false) as AdvertisingProviderAdAttribute;
        }

        public static AdvertisingFormatAttribute GetFormat(Type type)
        {
            return type == null
                ? null
                : Attribute.GetCustomAttribute(
                    type,
                    typeof(AdvertisingFormatAttribute),
                    true) as AdvertisingFormatAttribute;
        }
    }
}
