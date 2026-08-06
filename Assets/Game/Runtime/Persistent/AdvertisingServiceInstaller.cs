using System;
using UnityEngine;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.Advertising;
using UnityArchitect.Platforms.Unity.Scene;

namespace Game.Persistent
{
    [AddComponentMenu("Game/Persistent Services/Advertising")]
    [DisallowMultipleComponent]
    public sealed class AdvertisingServiceInstaller :
        UnitySceneServiceInstaller
    {
        [SerializeField]
        private AdvertisingCatalog catalog;

        [Tooltip(
            "Required project/provider adapter. Keep MAX, AdMob or another " +
            "SDK in its own optional assembly and factory asset.")]
        [SerializeField]
        private UnityAdvertisingProviderFactoryAsset providerFactory;

        [Tooltip(
            "Required when an enabled placement uses Suppress When Ad Free. " +
            "The project policy should resolve its entitlement state from " +
            "Save, IAP or a trusted backend service.")]
        [SerializeField]
        private UnityAdvertisingAccessPolicyFactoryAsset accessPolicyFactory;

        protected override void ValidateConfiguration()
        {
            AdvertisingCatalog requiredCatalog =
                Require(catalog, nameof(catalog));
            requiredCatalog.Validate();
            Require(providerFactory, nameof(providerFactory))
                .Validate(requiredCatalog);

            if (accessPolicyFactory != null)
            {
                accessPolicyFactory.Validate(requiredCatalog);
            }
            else if (HasAdFreeSuppressedPlacement(requiredCatalog))
            {
                throw new InvalidOperationException(
                    "Advertising catalog contains an enabled placement with " +
                    "Suppress When Ad Free, but no access policy factory is " +
                    "assigned.");
            }
        }

        protected override void ConfigureServices(
            ServiceCollection services)
        {
            var module = new UnityAdvertisingModule(
                catalog,
                providerFactory,
                accessPolicyFactory: accessPolicyFactory);

            module.ConfigureServices(services);
        }

        private static bool HasAdFreeSuppressedPlacement(
            AdvertisingCatalog advertisingCatalog)
        {
            for (int index = 0;
                 index < advertisingCatalog.Entries.Count;
                 index++)
            {
                AdvertisingPlacementEntry entry =
                    advertisingCatalog.Entries[index];

                if (entry.Enabled && entry.SuppressWhenAdFree)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
