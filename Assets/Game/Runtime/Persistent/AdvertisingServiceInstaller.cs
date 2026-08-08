using System;
using System.Collections.Generic;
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
        private static readonly IReadOnlyList<Type> PrivacyDependency =
            new[] { typeof(PrivacyConsentServiceInstaller) };

        private static readonly IReadOnlyList<Type>
            PrivacyAndEntitlementDependencies =
                new[]
                {
                    typeof(PrivacyConsentServiceInstaller),
                    typeof(EntitlementServiceInstaller)
                };

        [SerializeField]
        private AdvertisingCatalog catalog;

        [Tooltip(
            "Required when an enabled placement uses Suppress When Ad Free. " +
            "The project policy should resolve its entitlement state from " +
            "Save, IAP or a trusted backend service.")]
        [SerializeField]
        private UnityAdvertisingAccessPolicyFactoryAsset accessPolicyFactory;

        public override IReadOnlyList<Type> Dependencies =>
            accessPolicyFactory is EntitlementAdvertisingAccessPolicyFactoryAsset
                ? PrivacyAndEntitlementDependencies
                : PrivacyDependency;

        protected override void ValidateConfiguration()
        {
            AdvertisingCatalog requiredCatalog =
                Require(catalog, nameof(catalog));
            requiredCatalog.Validate();

            if (accessPolicyFactory != null)
            {
                accessPolicyFactory.Validate(requiredCatalog);
            }
            else if (HasRemovablePlacement(requiredCatalog))
            {
                throw new InvalidOperationException(
                    "Advertising catalog contains an enabled removable " +
                    "placement, but no access policy factory is assigned.");
            }
        }

        protected override void ConfigureServices(
            ServiceCollection services)
        {
            var module = new UnityAdvertisingModule(
                catalog,
                accessPolicyFactory: accessPolicyFactory);

            module.ConfigureServices(services);
        }

        private static bool HasRemovablePlacement(
            AdvertisingCatalog advertisingCatalog)
        {
            for (int index = 0;
                 index < advertisingCatalog.Placements.Count;
                 index++)
            {
                AdvertisingPlacementAsset placement =
                    advertisingCatalog.Placements[index];

                if (placement.Enabled && placement.IsRemovable)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
