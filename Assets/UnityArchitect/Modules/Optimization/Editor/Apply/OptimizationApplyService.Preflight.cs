using System;
using System.Collections.Generic;
using UnityEditor;

namespace UnityArchitect.Platforms.Unity.Optimization.Editor
{
    internal sealed partial class OptimizationApplyService
    {
        private bool TryValidateTransactionContext(
            OptimizationModels.OptimizationPlan plan,
            out OptimizationImporterGateway.PlatformState platform,
            out string error)
        {
            platform = null;
            error = string.Empty;
            if (plan.Platform == null || !plan.Platform.IsSupported ||
                string.IsNullOrWhiteSpace(plan.ConfigGuid) ||
                string.IsNullOrWhiteSpace(plan.ConfigFingerprint))
            {
                error = "The plan has no complete config or platform " +
                        "identity.";
                return false;
            }

            if (!_gateway.TryGetActiveConfiguration(
                    out string activeConfigGuid,
                    out string activeConfigFingerprint,
                    out error))
            {
                return false;
            }

            if (!string.Equals(
                    plan.ConfigGuid,
                    activeConfigGuid,
                    StringComparison.OrdinalIgnoreCase) ||
                !string.Equals(
                    plan.ConfigFingerprint,
                    activeConfigFingerprint,
                    StringComparison.Ordinal))
            {
                error = "The active optimization config changed after the " +
                        "plan was captured.";
                return false;
            }

            if (!_gateway.TryGetActivePlatform(
                    out OptimizationModels.PlatformDescriptor activePlatform,
                    out error))
            {
                return false;
            }

            platform = OptimizationImporterGateway.PlatformState
                .FromDescriptor(plan.Platform);
            if (platform == null || !platform.Matches(activePlatform))
            {
                error = "The active build target changed after the plan was " +
                        "captured.";
                platform = null;
                return false;
            }

            return true;
        }

        private bool TryPreflightAssets(
            IReadOnlyList<OptimizationModels.OptimizationPlanChange> changes,
            OptimizationImporterGateway.PlatformState platform,
            out List<OptimizationImporterGateway.AssetState> assets,
            out string error)
        {
            if (!TryGroupChangesByAsset(changes, out assets, out error))
            {
                return false;
            }

            for (int index = 0; index < assets.Count; index++)
            {
                if (!TryPreflightAsset(assets[index], platform, out error))
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>Builds one sorted asset state per asset GUID, rejecting duplicate or conflicting entries.</summary>
        private static bool TryGroupChangesByAsset(
            IReadOnlyList<OptimizationModels.OptimizationPlanChange> changes,
            out List<OptimizationImporterGateway.AssetState> assets,
            out string error)
        {
            assets = new List<OptimizationImporterGateway.AssetState>();
            error = string.Empty;
            var assetsByGuid = new Dictionary<string, OptimizationImporterGateway.AssetState>(
                StringComparer.OrdinalIgnoreCase);
            var propertyKeysByGuid = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);

            for (int index = 0; index < changes.Count; index++)
            {
                OptimizationModels.OptimizationPlanChange change = changes[index];

                if (!TryValidatePlanChange(change, out error))
                {
                    return false;
                }

                if (!assetsByGuid.TryGetValue(change.AssetGuid, out OptimizationImporterGateway.AssetState asset))
                {
                    asset = CreateAssetState(change);
                    assetsByGuid.Add(change.AssetGuid, asset);
                    propertyKeysByGuid.Add(change.AssetGuid, new HashSet<string>(StringComparer.Ordinal));
                    assets.Add(asset);
                }
                else if (!DescribesSameAsset(asset, change))
                {
                    error = $"Plan entries disagree about asset {change.AssetGuid}.";
                    return false;
                }

                if (!propertyKeysByGuid[change.AssetGuid].Add(
                        (int)change.Scope + "|" + change.PlatformName + "|" + (int)change.Property))
                {
                    error = $"Plan targets {change.AssetPath} / {change.Property} more than once.";
                    return false;
                }

                asset.properties.Add(CreatePropertyState(change));
            }

            SortAssets(assets);
            return true;
        }

        private static OptimizationImporterGateway.AssetState CreateAssetState(
            OptimizationModels.OptimizationPlanChange change)
        {
            return new OptimizationImporterGateway.AssetState
            {
                assetGuid = change.AssetGuid,
                assetPath = change.AssetPath,
                assetKind = (int)change.AssetKind,
                preApplyFingerprint = change.AssetStateFingerprint,
                postApplyFingerprint = string.Empty
            };
        }

        private static bool DescribesSameAsset(
            OptimizationImporterGateway.AssetState asset,
            OptimizationModels.OptimizationPlanChange change)
        {
            return string.Equals(asset.assetPath, change.AssetPath, StringComparison.OrdinalIgnoreCase) &&
                   asset.assetKind == (int)change.AssetKind &&
                   string.Equals(asset.preApplyFingerprint, change.AssetStateFingerprint, StringComparison.Ordinal);
        }

        private static OptimizationImporterGateway.PropertyState CreatePropertyState(
            OptimizationModels.OptimizationPlanChange change)
        {
            return new OptimizationImporterGateway.PropertyState
            {
                property = (int)change.Property,
                scope = (int)change.Scope,
                platformName = change.PlatformName,
                beforeValue = OptimizationImporterGateway.ValueState.FromModel(change.ExpectedValue),
                afterValue = OptimizationImporterGateway.ValueState.FromModel(change.DesiredValue)
            };
        }

        private static void SortAssets(List<OptimizationImporterGateway.AssetState> assets)
        {
            assets.Sort((left, right) => string.Compare(left.assetPath, right.assetPath, StringComparison.OrdinalIgnoreCase));

            for (int index = 0; index < assets.Count; index++)
            {
                assets[index].properties.Sort(
                    (left, right) =>
                    {
                        int scope = left.scope.CompareTo(right.scope);
                        if (scope != 0)
                        {
                            return scope;
                        }

                        int platform = string.CompareOrdinal(left.platformName, right.platformName);
                        return platform != 0 ? platform : left.property.CompareTo(right.property);
                    });
            }
        }

        /// <summary>Verifies the asset still matches the analysed state and that every change can be written.</summary>
        private bool TryPreflightAsset(
            OptimizationImporterGateway.AssetState asset,
            OptimizationImporterGateway.PlatformState platform,
            out string error)
        {
            if (!_gateway.TryResolveImporter(
                    asset.assetGuid,
                    asset.assetPath,
                    true,
                    asset.AssetKind,
                    out OptimizationImporterGateway.ResolvedImporter resolved,
                    out error) ||
                !_gateway.TryGetAssetFingerprint(resolved.Path, out string currentFingerprint, out error))
            {
                return false;
            }

            if (!string.Equals(currentFingerprint, asset.preApplyFingerprint, StringComparison.Ordinal))
            {
                error = $"Asset {resolved.Path} changed after analysis.";
                return false;
            }

            for (int index = 0; index < asset.properties.Count; index++)
            {
                if (!TryPreflightProperty(resolved, asset.properties[index], platform, out error))
                {
                    return false;
                }
            }

            return true;
        }

        private bool TryPreflightProperty(
            OptimizationImporterGateway.ResolvedImporter resolved,
            OptimizationImporterGateway.PropertyState property,
            OptimizationImporterGateway.PlatformState platform,
            out string error)
        {
            platform = OptimizationImporterGateway.ResolvePropertyPlatform(platform, property);
            if (!_gateway.TryReadProperty(
                    resolved.Importer,
                    property.Property,
                    property.Scope,
                    platform,
                    out OptimizationModels.OptimizationPropertyValue currentValue,
                    out error))
            {
                error = $"{resolved.Path}: {error}";
                return false;
            }

            if (!property.beforeValue.Matches(currentValue))
            {
                error = $"Expected value changed for {resolved.Path} / {property.Property} ({property.Scope}).";
                return false;
            }

            if (!OptimizationImporterGateway.TryValidateWriteProperty(
                    resolved.Importer,
                    property.Property,
                    property.Scope,
                    platform,
                    property.afterValue,
                    out error))
            {
                error = $"{resolved.Path}: {error}";
                return false;
            }

            property.beforeValue = OptimizationImporterGateway.ValueState.FromModel(currentValue);
            return true;
        }
    }
}
