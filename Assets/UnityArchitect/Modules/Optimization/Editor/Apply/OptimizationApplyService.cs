using System;
using System.Collections.Generic;
using UnityEditor;

namespace UnityArchitect.Platforms.Unity.Optimization.Editor
{
    internal sealed class OptimizationApplyService
    {
        private readonly OptimizationRestoreService _restoreService;
        private readonly OptimizationImporterGateway _gateway;

        public OptimizationApplyService(
            OptimizationRestoreService restoreService)
            : this(restoreService, new OptimizationImporterGateway())
        {
        }

        internal OptimizationApplyService(
            OptimizationRestoreService restoreService,
            OptimizationImporterGateway gateway)
        {
            _restoreService = restoreService ??
                throw new ArgumentNullException(nameof(restoreService));
            _gateway = gateway ??
                throw new ArgumentNullException(nameof(gateway));
        }

        public OptimizationModels.OptimizationApplyResult ApplySafe(
            OptimizationModels.OptimizationPlan plan)
        {
            if (plan == null)
            {
                return Result(
                    OptimizationModels.OptimizationApplyStatus.RejectedStale,
                    0,
                    string.Empty,
                    "The optimization plan is missing.");
            }

            var safeChanges =
                new List<OptimizationModels.OptimizationPlanChange>();
            for (int index = 0; index < plan.Changes.Count; index++)
            {
                OptimizationModels.OptimizationPlanChange change =
                    plan.Changes[index];
                if (change != null &&
                    change.Safety == OptimizationModels.ChangeSafety.Safe)
                {
                    safeChanges.Add(change);
                }
            }

            return ApplyChanges(
                plan,
                safeChanges,
                "Safe optimization changes",
                "Apply Safe Optimization Settings",
                "The plan contains no Safe importer changes.");
        }

        internal OptimizationModels.OptimizationApplyResult
            ApplyApprovedReviewChanges(
                OptimizationModels.OptimizationPlan plan,
                IReadOnlyCollection<string> approvedSelectionKeys)
        {
            if (plan == null)
            {
                return Result(
                    OptimizationModels.OptimizationApplyStatus.RejectedStale,
                    0,
                    string.Empty,
                    "The optimization plan is missing.");
            }

            if (approvedSelectionKeys == null ||
                approvedSelectionKeys.Count == 0)
            {
                return Result(
                    OptimizationModels.OptimizationApplyStatus.NoChanges,
                    0,
                    string.Empty,
                    "No Review Required importer changes are approved.");
            }

            var approvedKeys = new HashSet<string>(
                StringComparer.Ordinal);
            foreach (string selectionKey in approvedSelectionKeys)
            {
                if (string.IsNullOrWhiteSpace(selectionKey) ||
                    !approvedKeys.Add(selectionKey))
                {
                    return Result(
                        OptimizationModels.OptimizationApplyStatus
                            .RejectedStale,
                        0,
                        string.Empty,
                        "The approved review selection is invalid.");
                }
            }

            var approvedChanges =
                new List<OptimizationModels.OptimizationPlanChange>();
            for (int index = 0; index < plan.Changes.Count; index++)
            {
                OptimizationModels.OptimizationPlanChange change =
                    plan.Changes[index];
                if (change == null ||
                    !approvedKeys.Contains(change.SelectionKey))
                {
                    continue;
                }

                if (change.Safety !=
                    OptimizationModels.ChangeSafety.ReviewRequired)
                {
                    return Result(
                        OptimizationModels.OptimizationApplyStatus
                            .RejectedStale,
                        0,
                        string.Empty,
                        "Only Review Required plan changes can be " +
                        "explicitly approved.");
                }

                approvedChanges.Add(change);
            }

            if (approvedChanges.Count != approvedKeys.Count)
            {
                return Result(
                    OptimizationModels.OptimizationApplyStatus.RejectedStale,
                    0,
                    string.Empty,
                    "The approved review selection no longer belongs to " +
                        "the current plan.");
            }

            if (!TryValidateApprovedReviewSelection(
                    plan.Changes,
                    approvedChanges,
                    out string selectionError))
            {
                return Result(
                    OptimizationModels.OptimizationApplyStatus.RejectedStale,
                    0,
                    string.Empty,
                    selectionError);
            }

            return ApplyChanges(
                plan,
                approvedChanges,
                "approved Review Required changes",
                "Apply Approved Optimization Settings",
                "No Review Required importer changes are approved.");
        }

        private static bool TryValidateApprovedReviewSelection(
            IReadOnlyList<OptimizationModels.OptimizationPlanChange>
                planChanges,
            IReadOnlyList<OptimizationModels.OptimizationPlanChange>
                approvedChanges,
            out string error)
        {
            error = string.Empty;
            var approvedKeys = new HashSet<string>(StringComparer.Ordinal);
            for (int index = 0; index < approvedChanges.Count; index++)
            {
                approvedKeys.Add(approvedChanges[index].SelectionKey);
            }

            for (int index = 0; index < approvedChanges.Count; index++)
            {
                OptimizationModels.OptimizationPlanChange change =
                    approvedChanges[index];
                if (change.Property ==
                        OptimizationModels.ImporterProperty
                            .AudioSampleRateSetting &&
                    change.DesiredValue != null &&
                    (AudioSampleRateSetting)change.DesiredValue.IntegerValue ==
                        AudioSampleRateSetting.OverrideSampleRate &&
                    ContainsApprovedSampleRateProperty(
                        planChanges,
                        change,
                        OptimizationModels.ImporterProperty
                            .AudioSampleRateOverride) &&
                    !ContainsApprovedSampleRateProperty(
                        approvedChanges,
                        change,
                        OptimizationModels.ImporterProperty
                            .AudioSampleRateOverride))
                {
                    error = "Audio Override Sample Rate requires approving " +
                            "both its policy and Hz field together.";
                    return false;
                }

                if (change.Property !=
                    OptimizationModels.ImporterProperty
                        .AudioSampleRateOverride)
                {
                    continue;
                }

                for (int planIndex = 0;
                     planIndex < planChanges.Count;
                     planIndex++)
                {
                    OptimizationModels.OptimizationPlanChange candidate =
                        planChanges[planIndex];
                    if (candidate == null || candidate.Property !=
                            OptimizationModels.ImporterProperty
                                .AudioSampleRateSetting ||
                        !IsSameAssetAndScope(change, candidate) ||
                        candidate.DesiredValue == null ||
                        (AudioSampleRateSetting)
                        candidate.DesiredValue.IntegerValue !=
                            AudioSampleRateSetting.OverrideSampleRate)
                    {
                        continue;
                    }

                    if (!approvedKeys.Contains(candidate.SelectionKey))
                    {
                        error = "Audio Override Sample Rate requires " +
                                "approving both its policy and Hz field " +
                                "together.";
                        return false;
                    }
                }
            }

            return true;
        }

        private static bool ContainsApprovedSampleRateProperty(
            IReadOnlyList<OptimizationModels.OptimizationPlanChange> changes,
            OptimizationModels.OptimizationPlanChange source,
            OptimizationModels.ImporterProperty property)
        {
            for (int index = 0; index < changes.Count; index++)
            {
                OptimizationModels.OptimizationPlanChange candidate =
                    changes[index];
                if (candidate.Property == property &&
                    IsSameAssetAndScope(source, candidate))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool IsSameAssetAndScope(
            OptimizationModels.OptimizationPlanChange left,
            OptimizationModels.OptimizationPlanChange right)
        {
            return left != null && right != null &&
                   string.Equals(
                       left.AssetGuid,
                       right.AssetGuid,
                       StringComparison.OrdinalIgnoreCase) &&
                   left.Scope == right.Scope;
        }

        internal OptimizationModels.OptimizationApplyResult Apply(
            OptimizationModels.OptimizationPlan plan)
        {
            return ApplySafe(plan);
        }

        private OptimizationModels.OptimizationApplyResult ApplyChanges(
            OptimizationModels.OptimizationPlan plan,
            IReadOnlyList<OptimizationModels.OptimizationPlanChange> changes,
            string changeDescription,
            string undoName,
            string noChangesMessage)
        {
            if (changes == null || changes.Count == 0)
            {
                return Result(
                    OptimizationModels.OptimizationApplyStatus.NoChanges,
                    0,
                    string.Empty,
                    noChangesMessage);
            }

            if (!_gateway.IsEditorReady(out string editorError))
            {
                return Result(
                    OptimizationModels.OptimizationApplyStatus.RejectedStale,
                    0,
                    string.Empty,
                    editorError);
            }

            if (!TryValidateTransactionContext(
                    plan,
                    out OptimizationImporterGateway.PlatformState platform,
                    out string contextError))
            {
                return Result(
                    OptimizationModels.OptimizationApplyStatus.RejectedStale,
                    0,
                    string.Empty,
                    contextError);
            }

            if (!TryPreflightAssets(
                    changes,
                    platform,
                    out List<OptimizationImporterGateway.AssetState> assets,
                    out string preflightError))
            {
                return Result(
                    OptimizationModels.OptimizationApplyStatus.RejectedStale,
                    0,
                    string.Empty,
                    preflightError);
            }

            if (!TryValidateTransactionContext(
                    plan,
                    out OptimizationImporterGateway.PlatformState
                        recheckedPlatform,
                    out contextError) ||
                !PlatformsEqual(platform, recheckedPlatform))
            {
                return Result(
                    OptimizationModels.OptimizationApplyStatus.RejectedStale,
                    0,
                    string.Empty,
                    string.IsNullOrEmpty(contextError)
                        ? "The active build target changed during preflight."
                        : contextError);
            }

            if (!_restoreService.TryCreatePreparedRestorePoint(
                    plan,
                    assets,
                    out OptimizationImporterGateway.RestorePointState
                        restorePoint,
                    out string restorePointPath,
                    out string restorePointError))
            {
                return Result(
                    OptimizationModels.OptimizationApplyStatus
                        .FailedBeforeMutation,
                    0,
                    string.Empty,
                    "No importer was changed because the mandatory restore " +
                    "point could not be persisted: " + restorePointError);
            }

            string operationError = ApplyAndVerify(
                plan,
                assets,
                platform,
                undoName);
            if (string.IsNullOrEmpty(operationError) &&
                !_restoreService.TryCommitRestorePoint(
                    restorePointPath,
                    restorePoint,
                    out operationError))
            {
                operationError = "Restore point commit failed: " +
                                 operationError;
            }

            if (string.IsNullOrEmpty(operationError))
            {
                return Result(
                    OptimizationModels.OptimizationApplyStatus.Succeeded,
                    assets.Count,
                    restorePointPath,
                    $"Applied {changeDescription} to {assets.Count} " +
                    "importer(s).");
            }

            bool rolledBack = TryRollback(
                assets,
                platform,
                out string rollbackError);
            string message = "Optimization apply failed: " + operationError;
            if (!string.IsNullOrEmpty(rollbackError))
            {
                message += " Rollback: " + rollbackError;
            }

            _restoreService.MarkRestorePointFailed(
                restorePointPath,
                restorePoint,
                message,
                rolledBack);
            return Result(
                rolledBack
                    ? OptimizationModels.OptimizationApplyStatus
                        .FailedRolledBack
                    : OptimizationModels.OptimizationApplyStatus
                        .FailedRollbackIncomplete,
                0,
                restorePointPath,
                message);
        }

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
            assets = new List<OptimizationImporterGateway.AssetState>();
            error = string.Empty;
            var assetsByGuid = new Dictionary<string,
                OptimizationImporterGateway.AssetState>(
                StringComparer.OrdinalIgnoreCase);
            var propertyKeysByGuid = new Dictionary<string, HashSet<string>>(
                StringComparer.OrdinalIgnoreCase);

            for (int index = 0; index < changes.Count; index++)
            {
                OptimizationModels.OptimizationPlanChange change =
                    changes[index];
                if (!TryValidatePlanChange(change, out error))
                {
                    return false;
                }

                if (!assetsByGuid.TryGetValue(
                        change.AssetGuid,
                        out OptimizationImporterGateway.AssetState asset))
                {
                    asset = new OptimizationImporterGateway.AssetState
                    {
                        assetGuid = change.AssetGuid,
                        assetPath = change.AssetPath,
                        assetKind = (int)change.AssetKind,
                        preApplyFingerprint =
                            change.AssetStateFingerprint,
                        postApplyFingerprint = string.Empty
                    };
                    assetsByGuid.Add(change.AssetGuid, asset);
                    propertyKeysByGuid.Add(
                        change.AssetGuid,
                        new HashSet<string>(StringComparer.Ordinal));
                    assets.Add(asset);
                }
                else if (!string.Equals(
                             asset.assetPath,
                             change.AssetPath,
                             StringComparison.OrdinalIgnoreCase) ||
                         asset.assetKind != (int)change.AssetKind ||
                         !string.Equals(
                             asset.preApplyFingerprint,
                             change.AssetStateFingerprint,
                             StringComparison.Ordinal))
                {
                    error = $"Plan entries disagree about asset " +
                            $"{change.AssetGuid}.";
                    return false;
                }

                string propertyKey =
                    (int)change.Scope + "|" + (int)change.Property;
                HashSet<string> propertyKeys =
                    propertyKeysByGuid[change.AssetGuid];
                if (!propertyKeys.Add(propertyKey))
                {
                    error = $"Plan targets {change.AssetPath} / " +
                            $"{change.Property} more than once.";
                    return false;
                }

                asset.properties.Add(
                    new OptimizationImporterGateway.PropertyState
                    {
                        property = (int)change.Property,
                        scope = (int)change.Scope,
                        beforeValue = OptimizationImporterGateway.ValueState
                            .FromModel(change.ExpectedValue),
                        afterValue = OptimizationImporterGateway.ValueState
                            .FromModel(change.DesiredValue)
                    });
            }

            assets.Sort((left, right) => string.Compare(
                left.assetPath,
                right.assetPath,
                StringComparison.OrdinalIgnoreCase));
            for (int assetIndex = 0;
                 assetIndex < assets.Count;
                 assetIndex++)
            {
                OptimizationImporterGateway.AssetState asset =
                    assets[assetIndex];
                asset.properties.Sort((left, right) =>
                {
                    int scope = left.scope.CompareTo(right.scope);
                    return scope != 0
                        ? scope
                        : left.property.CompareTo(right.property);
                });

                if (!_gateway.TryResolveImporter(
                        asset.assetGuid,
                        asset.assetPath,
                        true,
                        asset.AssetKind,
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

                if (!string.Equals(
                        currentFingerprint,
                        asset.preApplyFingerprint,
                        StringComparison.Ordinal))
                {
                    error = $"Asset {resolved.Path} changed after analysis.";
                    return false;
                }

                for (int propertyIndex = 0;
                     propertyIndex < asset.properties.Count;
                     propertyIndex++)
                {
                    OptimizationImporterGateway.PropertyState property =
                        asset.properties[propertyIndex];
                    if (!_gateway.TryReadProperty(
                            resolved.Importer,
                            property.Property,
                            property.Scope,
                            platform,
                            out OptimizationModels.OptimizationPropertyValue
                                currentValue,
                            out error))
                    {
                        error = $"{resolved.Path}: {error}";
                        return false;
                    }

                    if (!property.beforeValue.Matches(currentValue))
                    {
                        error = $"Expected value changed for " +
                                $"{resolved.Path} / {property.Property} " +
                                $"({property.Scope}).";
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

                    property.beforeValue =
                        OptimizationImporterGateway.ValueState.FromModel(
                            currentValue);
                }
            }

            return true;
        }

        private string ApplyAndVerify(
            OptimizationModels.OptimizationPlan plan,
            IReadOnlyList<OptimizationImporterGateway.AssetState> assets,
            OptimizationImporterGateway.PlatformState platform,
            string undoName)
        {
            string error = string.Empty;
            try
            {
                using (OptimizationAssetPostprocessor.Suppress(
                           GetAssetPaths(assets)))
                {
                    for (int index = 0; index < assets.Count; index++)
                    {
                        if (!_gateway.TryWriteAsset(
                                assets[index],
                                platform,
                                OptimizationImporterGateway
                                    .StoredValueSelection.After,
                                true,
                                undoName,
                                out string ignoredPath,
                                out error))
                        {
                            return error;
                        }
                    }
                }
            }
            catch (Exception exception)
            {
                return "Importer write failed: " + exception.Message;
            }

            for (int index = 0; index < assets.Count; index++)
            {
                OptimizationImporterGateway.AssetState asset = assets[index];
                if (!_gateway.TryVerifyAsset(
                        asset,
                        platform,
                        OptimizationImporterGateway.StoredValueSelection
                            .After,
                        true,
                        string.Empty,
                        out string postApplyFingerprint,
                        out error))
                {
                    return error;
                }

                asset.postApplyFingerprint = postApplyFingerprint;
            }

            if (!TryValidateTransactionContext(
                    plan,
                    out OptimizationImporterGateway.PlatformState
                        currentPlatform,
                    out error) ||
                !PlatformsEqual(platform, currentPlatform))
            {
                return string.IsNullOrEmpty(error)
                    ? "The transaction context changed during import."
                    : error;
            }

            return string.Empty;
        }

        private bool TryRollback(
            IReadOnlyList<OptimizationImporterGateway.AssetState> assets,
            OptimizationImporterGateway.PlatformState platform,
            out string error)
        {
            var failures = new List<string>();
            try
            {
                using (OptimizationAssetPostprocessor.Suppress(
                           GetAssetPaths(assets)))
                {
                    for (int index = 0; index < assets.Count; index++)
                    {
                        if (!_gateway.TryWriteAsset(
                                assets[index],
                                platform,
                                OptimizationImporterGateway
                                    .StoredValueSelection.Before,
                                false,
                                null,
                                out string ignoredPath,
                                out string writeError))
                        {
                            failures.Add(writeError);
                        }
                    }
                }
            }
            catch (Exception exception)
            {
                failures.Add(exception.Message);
            }

            for (int index = 0; index < assets.Count; index++)
            {
                OptimizationImporterGateway.AssetState asset = assets[index];
                if (!_gateway.TryVerifyAsset(
                        asset,
                        platform,
                        OptimizationImporterGateway.StoredValueSelection
                            .Before,
                        false,
                        asset.preApplyFingerprint,
                        out string ignoredFingerprint,
                        out string verifyError))
                {
                    failures.Add(verifyError);
                }
            }

            error = string.Join(" ", failures.ToArray());
            return failures.Count == 0;
        }

        private static IReadOnlyList<string> GetAssetPaths(
            IReadOnlyList<OptimizationImporterGateway.AssetState> assets)
        {
            var paths = new List<string>(assets.Count);
            for (int index = 0; index < assets.Count; index++)
            {
                if (assets[index] != null &&
                    !string.IsNullOrEmpty(assets[index].assetPath))
                {
                    paths.Add(assets[index].assetPath);
                }
            }

            return paths;
        }

        private static bool TryValidatePlanChange(
            OptimizationModels.OptimizationPlanChange change,
            out string error)
        {
            error = string.Empty;
            if (change == null ||
                string.IsNullOrWhiteSpace(change.AssetGuid) ||
                string.IsNullOrWhiteSpace(change.AssetPath) ||
                string.IsNullOrWhiteSpace(change.AssetStateFingerprint) ||
                change.ExpectedValue == null ||
                change.DesiredValue == null ||
                change.Property ==
                    OptimizationModels.ImporterProperty.None ||
                !Enum.IsDefined(
                    typeof(OptimizationModels.ImporterProperty),
                    change.Property) ||
                !Enum.IsDefined(
                    typeof(OptimizationModels.ImporterSettingScope),
                    change.Scope) ||
                (change.AssetKind != OptimizationModels.AssetKind.Texture &&
                 change.AssetKind != OptimizationModels.AssetKind.Audio))
            {
                error = "The plan contains an incomplete importer change.";
                return false;
            }

            if (change.ExpectedValue.Equals(change.DesiredValue))
            {
                error = $"Plan change {change.AssetPath} / " +
                        $"{change.Property} is a no-op.";
                return false;
            }

            return true;
        }

        private static bool PlatformsEqual(
            OptimizationImporterGateway.PlatformState left,
            OptimizationImporterGateway.PlatformState right)
        {
            return left != null && right != null &&
                   left.buildTarget == right.buildTarget &&
                   left.buildTargetGroup == right.buildTargetGroup &&
                   string.Equals(
                       left.importerPlatformName,
                       right.importerPlatformName,
                       StringComparison.Ordinal);
        }

        private static OptimizationModels.OptimizationApplyResult Result(
            OptimizationModels.OptimizationApplyStatus status,
            int appliedAssetCount,
            string restorePointPath,
            string message)
        {
            return new OptimizationModels.OptimizationApplyResult(
                status,
                appliedAssetCount,
                restorePointPath,
                message);
        }
    }
}
