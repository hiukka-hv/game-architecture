using System;
using UnityArchitect.Platforms.Unity.Advertising.Editor;

namespace UnityArchitect.Platforms.Unity.Advertising.MAX.Editor
{
    public sealed class MaxAdvertisingConsentEditorIntegration :
        IAdvertisingConsentProviderEditorIntegration
    {
        public Type ProviderType =>
            typeof(MaxAdvertisingProviderFactoryAsset);

        public AdvertisingConsentProviderEditorStatus GetStatus(
            UnityAdvertisingProviderFactoryAsset provider)
        {
            MaxAdvertisingProviderFactoryAsset maxProvider =
                RequireProvider(provider);
            bool synchronized =
                MaxAdvertisingConsentBuildSynchronizer
                    .TryGetSynchronizationStatus(
                        maxProvider,
                        out bool isSelected,
                        out string message);

            if (!isSelected)
            {
                synchronized = false;
                message = string.IsNullOrWhiteSpace(message)
                    ? "MAX is not the active Primary Consent Provider."
                    : message;
            }

            return new AdvertisingConsentProviderEditorStatus(
                synchronized,
                synchronized
                    ? $"MAX SDK Consent: Synchronized\n{message}"
                    : $"MAX SDK Consent: Out of sync\n{message}",
                true,
                "Repair MAX Consent Settings");
        }

        public void Repair(
            UnityAdvertisingProviderFactoryAsset provider)
        {
            RequireProvider(provider);
            MaxAdvertisingConsentBuildSynchronizer.Synchronize();
        }

        private static MaxAdvertisingProviderFactoryAsset RequireProvider(
            UnityAdvertisingProviderFactoryAsset provider)
        {
            return provider as MaxAdvertisingProviderFactoryAsset
                ?? throw new ArgumentException(
                    "MAX consent Editor integration requires a MAX Advertising provider asset.",
                    nameof(provider));
        }
    }
}
