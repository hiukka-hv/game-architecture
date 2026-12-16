using System;
using System.Collections.Generic;
using System.IO;

namespace UnityArchitect.Platforms.Unity.Optimization.Editor
{
    internal sealed partial class OptimizationRestoreService
    {
        private bool TryPreflightRestore(
            OptimizationImporterGateway.RestorePointState restorePoint,
            out List<OptimizationImporterGateway.AssetState> compensation,
            out string error)
        {
            compensation =
                new List<OptimizationImporterGateway.AssetState>(
                    restorePoint.assets.Count);
            error = string.Empty;

            for (int assetIndex = 0;
                 assetIndex < restorePoint.assets.Count;
                 assetIndex++)
            {
                OptimizationImporterGateway.AssetState storedAsset =
                    restorePoint.assets[assetIndex];
                if (!TryPreflightRestoreAsset(
                        restorePoint,
                        storedAsset,
                        out OptimizationImporterGateway.AssetState currentAsset,
                        out error))
                {
                    return false;
                }

                compensation.Add(currentAsset);
            }

            return true;
        }

        private bool TryPreflightRestoreAsset(
            OptimizationImporterGateway.RestorePointState restorePoint,
            OptimizationImporterGateway.AssetState storedAsset,
            out OptimizationImporterGateway.AssetState currentAsset,
            out string error)
        {
            currentAsset = null;
            if (!_gateway.TryResolveImporter(
                    storedAsset.assetGuid,
                    storedAsset.assetPath,
                    false,
                    storedAsset.AssetKind,
                    out OptimizationImporterGateway.ResolvedImporter
                        resolved,
                    out error) ||
                !_gateway.TryGetAssetFingerprint(
                    resolved.Path,
                    out string currentFingerprint,
                    out error))
            {
                return false;
            }

            currentAsset = new OptimizationImporterGateway.AssetState
            {
                assetGuid = resolved.Guid,
                assetPath = resolved.Path,
                assetKind = storedAsset.assetKind,
                preApplyFingerprint = currentFingerprint,
                postApplyFingerprint = string.Empty
            };

            for (int propertyIndex = 0;
                 propertyIndex < storedAsset.properties.Count;
                 propertyIndex++)
            {
                if (!TryPreflightRestoreProperty(
                        restorePoint,
                        resolved,
                        storedAsset.properties[propertyIndex],
                        out OptimizationImporterGateway.PropertyState currentProperty,
                        out error))
                {
                    return false;
                }

                currentAsset.properties.Add(currentProperty);
            }

            return true;
        }

        private bool TryPreflightRestoreProperty(
            OptimizationImporterGateway.RestorePointState restorePoint,
            OptimizationImporterGateway.ResolvedImporter resolved,
            OptimizationImporterGateway.PropertyState storedProperty,
            out OptimizationImporterGateway.PropertyState currentProperty,
            out string error)
        {
            currentProperty = null;
            if (!_gateway.TryReadProperty(
                    resolved.Importer,
                    storedProperty.Property,
                    storedProperty.Scope,
                    OptimizationImporterGateway.ResolvePropertyPlatform(restorePoint.platform, storedProperty),
                    out OptimizationModels.OptimizationPropertyValue
                        currentValue,
                    out error))
            {
                error = $"{resolved.Path}: {error}";
                return false;
            }

            bool isExpectedState = restorePoint.isCommitted
                ? storedProperty.afterValue.Matches(currentValue)
                : storedProperty.beforeValue.Matches(currentValue) ||
                  storedProperty.afterValue.Matches(currentValue);
            if (!isExpectedState)
            {
                error = restorePoint.isCommitted
                    ? $"Asset {resolved.Path} no longer has the " +
                      $"expected post-apply value for " +
                      $"{storedProperty.Property}."
                    : $"Recovery point {resolved.Path} has an " +
                      $"unexpected value for " +
                      $"{storedProperty.Property}.";
                return false;
            }

            currentProperty = new OptimizationImporterGateway.PropertyState
            {
                property = storedProperty.property,
                scope = storedProperty.scope,
                platformName = storedProperty.platformName,
                beforeValue = OptimizationImporterGateway
                    .ValueState.FromModel(currentValue),
                afterValue = OptimizationImporterGateway
                    .ValueState.FromModel(currentValue)
            };
            return true;
        }
    }
}
