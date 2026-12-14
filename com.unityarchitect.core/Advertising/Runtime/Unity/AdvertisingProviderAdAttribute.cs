using System;
using UnityArchitect.Systems.Advertising;

namespace UnityArchitect.Platforms.Unity.Advertising
{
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
}
