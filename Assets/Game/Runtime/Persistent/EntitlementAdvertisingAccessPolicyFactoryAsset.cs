using System;
using System.Collections.Generic;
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

        public override IAdvertisingAccessPolicy CreatePolicy(
            IServiceProvider services,
            AdvertisingCatalog catalog)
        {
            if (services == null)
            {
                throw new ArgumentNullException(nameof(services));
            }

            ValidateConfiguration(catalog);

            return new EntitlementAdvertisingAccessPolicy(
                services.GetRequiredService<IEntitlementService>(),
                BuildEntitlementMap(catalog));
        }

        public override void Validate(AdvertisingCatalog catalog)
        {
            ValidateConfiguration(catalog);
        }

        private void ValidateConfiguration(AdvertisingCatalog catalog)
        {
            if (catalog == null)
            {
                throw new InvalidOperationException(
                    $"Advertising entitlement policy '{name}' requires an advertising catalog.");
            }

            if (entitlementCatalog == null)
            {
                throw new InvalidOperationException(
                    $"Advertising entitlement policy '{name}' requires an entitlement catalog.");
            }

            catalog.Validate();
            entitlementCatalog.Validate();

            for (int index = 0;
                 index < catalog.RemovalPackages.Count;
                 index++)
            {
                AdvertisingRemovalPackageAsset package =
                    catalog.RemovalPackages[index];
                string entitlementId = package.EntitlementId.Trim();

                if (!entitlementCatalog.Contains(entitlementId))
                {
                    throw new InvalidOperationException(
                        $"Advertising removal package '{package.name}' references entitlement '{entitlementId}', which is not in catalog '{entitlementCatalog.name}'.");
                }
            }
        }

        private static IReadOnlyDictionary<string, string[]>
            BuildEntitlementMap(AdvertisingCatalog catalog)
        {
            var mutable = new Dictionary<string, List<string>>(
                StringComparer.Ordinal);

            for (int packageIndex = 0;
                 packageIndex < catalog.RemovalPackages.Count;
                 packageIndex++)
            {
                AdvertisingRemovalPackageAsset package =
                    catalog.RemovalPackages[packageIndex];
                string entitlementId = package.EntitlementId.Trim();

                for (int placementIndex = 0;
                     placementIndex < package.RemovedPlacements.Count;
                     placementIndex++)
                {
                    string placementId =
                        package.RemovedPlacements[placementIndex].Id;

                    if (!mutable.TryGetValue(
                            placementId,
                            out List<string> entitlementIds))
                    {
                        entitlementIds = new List<string>();
                        mutable.Add(placementId, entitlementIds);
                    }

                    entitlementIds.Add(entitlementId);
                }
            }

            var result = new Dictionary<string, string[]>(
                StringComparer.Ordinal);

            foreach (KeyValuePair<string, List<string>> pair in mutable)
            {
                result.Add(pair.Key, pair.Value.ToArray());
            }

            return result;
        }
    }

    internal sealed class EntitlementAdvertisingAccessPolicy :
        IAdvertisingAccessPolicy,
        IAdvertisingAccessPolicyChangeSource
    {
        private const string NotReadyReason =
            "Entitlements are not ready; removable advertising is blocked.";
        private const string DegradedReason =
            "Entitlements are degraded; removable advertising is blocked.";
        private const string RemovedReason =
            "The player owns a package that removes this advertisement.";
        private const string UnknownReason =
            "A Remove Ads package entitlement is unknown.";
        private const string MissingMappingReason =
            "The removable advertising placement has no entitlement mapping.";

        private readonly IEntitlementService _entitlements;
        private readonly IReadOnlyDictionary<string, string[]>
            _entitlementIdsByPlacement;
        private bool _disposed;

        public event Action Changed;

        public EntitlementAdvertisingAccessPolicy(
            IEntitlementService entitlements,
            IReadOnlyDictionary<string, string[]>
                entitlementIdsByPlacement)
        {
            _entitlements = entitlements
                ?? throw new ArgumentNullException(nameof(entitlements));
            _entitlementIdsByPlacement = entitlementIdsByPlacement
                ?? throw new ArgumentNullException(
                    nameof(entitlementIdsByPlacement));
            _entitlements.Changed += HandleEntitlementsChanged;
        }

        public AdvertisingAccessDecision Evaluate(
            AdvertisingPlacementDefinition placement)
        {
            if (placement == null)
            {
                throw new ArgumentNullException(nameof(placement));
            }

            if (_disposed)
            {
                throw new ObjectDisposedException(
                    nameof(EntitlementAdvertisingAccessPolicy));
            }

            if (!placement.IsRemovable)
            {
                return AdvertisingAccessDecision.Allow();
            }

            if (!_entitlementIdsByPlacement.TryGetValue(
                    placement.Id,
                    out string[] entitlementIds) ||
                entitlementIds.Length == 0)
            {
                return AdvertisingAccessDecision.Block(MissingMappingReason);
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

            bool hasUnknownEntitlement = false;

            for (int index = 0; index < entitlementIds.Length; index++)
            {
                string entitlementId = entitlementIds[index];

                if (_entitlements.HasAccess(entitlementId))
                {
                    return AdvertisingAccessDecision.Block(RemovedReason);
                }

                if (!snapshot.TryGet(
                        entitlementId,
                        out EntitlementRecord record) ||
                    record.State == EntitlementAccessState.Unknown)
                {
                    hasUnknownEntitlement = true;
                }
            }

            return hasUnknownEntitlement
                ? AdvertisingAccessDecision.Block(UnknownReason)
                : AdvertisingAccessDecision.Allow();
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _entitlements.Changed -= HandleEntitlementsChanged;
            Changed = null;
        }

        private void HandleEntitlementsChanged(
            EntitlementServiceSnapshot snapshot)
        {
            if (!_disposed)
            {
                Changed?.Invoke();
            }
        }
    }
}
