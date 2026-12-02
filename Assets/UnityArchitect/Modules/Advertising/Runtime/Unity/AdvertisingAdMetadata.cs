using System;
using UnityArchitect.Systems.Advertising;

namespace UnityArchitect.Platforms.Unity.Advertising
{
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
