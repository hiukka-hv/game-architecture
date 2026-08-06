using System;
using UnityEngine;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.Advertising;
using UnityArchitect.Platforms.Unity.Entitlements;
using UnityArchitect.Systems.Advertising;
using UnityArchitect.Systems.Entitlements;

namespace Game.Persistent
{
    [CreateAssetMenu(
        fileName = "EntitlementAdvertisingAccessPolicy",
        menuName =
            "Unity Architect/Advertising/Access Policies/Entitlement")]
    public sealed class EntitlementAdvertisingAccessPolicyFactoryAsset :
        UnityAdvertisingAccessPolicyFactoryAsset
    {
        [SerializeField]
        private EntitlementCatalog entitlementCatalog;

        [SerializeField]
        private string adFreeEntitlementId = "remove_ads";

        public override IAdvertisingAccessPolicy CreatePolicy(
            IServiceProvider services)
        {
            if (services == null)
            {
                throw new ArgumentNullException(nameof(services));
            }

            ValidateEntitlementConfiguration();

            return new EntitlementAdvertisingAccessPolicy(
                services.GetRequiredService<IEntitlementService>(),
                adFreeEntitlementId.Trim());
        }

        public override void Validate(AdvertisingCatalog catalog)
        {
            if (catalog == null)
            {
                throw new ArgumentNullException(nameof(catalog));
            }

            ValidateEntitlementConfiguration();
        }

        private void ValidateEntitlementConfiguration()
        {
            if (entitlementCatalog == null)
            {
                throw new InvalidOperationException(
                    $"Advertising entitlement policy '{name}' requires an entitlement catalog.");
            }

            entitlementCatalog.Validate();
            string normalized = EntitlementId.Require(
                adFreeEntitlementId,
                nameof(adFreeEntitlementId));

            if (!entitlementCatalog.Contains(normalized))
            {
                throw new InvalidOperationException(
                    $"Advertising entitlement policy '{name}' references " +
                    $"'{normalized}', which is not in catalog " +
                    $"'{entitlementCatalog.name}'.");
            }
        }
    }

    internal sealed class EntitlementAdvertisingAccessPolicy :
        IAdvertisingAccessPolicy
    {
        private const string NotReadyReason =
            "Entitlements are not ready; suppressible advertising is blocked.";
        private const string DegradedReason =
            "Entitlements are degraded; suppressible advertising is blocked.";
        private const string AdFreeReason =
            "The player owns the ad-free entitlement.";
        private const string UnknownReason =
            "The ad-free entitlement is unknown.";

        private readonly IEntitlementService _entitlements;
        private readonly string _adFreeEntitlementId;

        public EntitlementAdvertisingAccessPolicy(
            IEntitlementService entitlements,
            string adFreeEntitlementId)
        {
            _entitlements = entitlements
                ?? throw new ArgumentNullException(nameof(entitlements));
            _adFreeEntitlementId = EntitlementId.Require(
                adFreeEntitlementId,
                nameof(adFreeEntitlementId));
        }

        public AdvertisingAccessDecision Evaluate(
            AdvertisingPlacementDefinition placement)
        {
            if (placement == null)
            {
                throw new ArgumentNullException(nameof(placement));
            }

            if (!placement.SuppressWhenAdFree)
            {
                return AdvertisingAccessDecision.Allow();
            }

            EntitlementServiceSnapshot snapshot = _entitlements.Current;

            if (snapshot.State == EntitlementServiceState.Degraded)
            {
                return AdvertisingAccessDecision.Block(DegradedReason);
            }

            if (snapshot.State != EntitlementServiceState.Ready)
            {
                return AdvertisingAccessDecision.Block(NotReadyReason);
            }

            if (_entitlements.HasAccess(_adFreeEntitlementId))
            {
                return AdvertisingAccessDecision.Block(AdFreeReason);
            }

            if (!snapshot.TryGet(
                    _adFreeEntitlementId,
                    out EntitlementRecord record) ||
                record.State == EntitlementAccessState.Unknown)
            {
                return AdvertisingAccessDecision.Block(UnknownReason);
            }

            return AdvertisingAccessDecision.Allow();
        }
    }
}
