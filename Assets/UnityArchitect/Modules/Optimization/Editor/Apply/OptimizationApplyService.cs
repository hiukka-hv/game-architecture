using System;
using System.Collections.Generic;
using UnityEditor;

namespace UnityArchitect.Platforms.Unity.Optimization.Editor
{
    internal sealed partial class OptimizationApplyService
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
                return Result(OptimizationModels.OptimizationApplyStatus.NoChanges, 0, string.Empty, noChangesMessage);
            }

            if (!TryPrepareTransaction(
                    plan,
                    changes,
                    out OptimizationImporterGateway.PlatformState platform,
                    out List<OptimizationImporterGateway.AssetState> assets,
                    out string staleError))
            {
                return Result(OptimizationModels.OptimizationApplyStatus.RejectedStale, 0, string.Empty, staleError);
            }

            if (!_restoreService.TryCreatePreparedRestorePoint(
                    plan,
                    assets,
                    out OptimizationImporterGateway.RestorePointState restorePoint,
                    out string restorePointPath,
                    out string restorePointError))
            {
                return Result(
                    OptimizationModels.OptimizationApplyStatus.FailedBeforeMutation,
                    0,
                    string.Empty,
                    "No importer was changed because the mandatory restore point could not be persisted: " +
                    restorePointError);
            }

            string operationError = ApplyAndVerify(plan, assets, platform, undoName);

            if (string.IsNullOrEmpty(operationError) &&
                !_restoreService.TryCommitRestorePoint(restorePointPath, restorePoint, out operationError))
            {
                operationError = "Restore point commit failed: " + operationError;
            }

            if (string.IsNullOrEmpty(operationError))
            {
                return Result(
                    OptimizationModels.OptimizationApplyStatus.Succeeded,
                    assets.Count,
                    restorePointPath,
                    $"Applied {changeDescription} to {assets.Count} importer(s).");
            }

            return RollBackAndReport(assets, platform, restorePointPath, restorePoint, operationError);
        }

        /// <summary>
        /// Checks the editor, the plan context and every asset before anything is written, then re-checks the
        /// context because preflight can take long enough for the build target to change.
        /// </summary>
        private bool TryPrepareTransaction(
            OptimizationModels.OptimizationPlan plan,
            IReadOnlyList<OptimizationModels.OptimizationPlanChange> changes,
            out OptimizationImporterGateway.PlatformState platform,
            out List<OptimizationImporterGateway.AssetState> assets,
            out string error)
        {
            platform = null;
            assets = null;

            if (!_gateway.IsEditorReady(out error) ||
                !TryValidateTransactionContext(plan, out platform, out error) ||
                !TryPreflightAssets(changes, platform, out assets, out error))
            {
                return false;
            }

            if (!TryValidateTransactionContext(
                    plan,
                    out OptimizationImporterGateway.PlatformState recheckedPlatform,
                    out error) ||
                !PlatformsEqual(platform, recheckedPlatform))
            {
                if (string.IsNullOrEmpty(error))
                {
                    error = "The active build target changed during preflight.";
                }

                return false;
            }

            return true;
        }

        private string ApplyAndVerify(
            OptimizationModels.OptimizationPlan plan,
            IReadOnlyList<OptimizationImporterGateway.AssetState> assets,
            OptimizationImporterGateway.PlatformState platform,
            string undoName)
        {
            string error = WriteAssets(assets, platform, undoName);
            if (!string.IsNullOrEmpty(error))
            {
                return error;
            }

            error = VerifyAssets(assets, platform);
            if (!string.IsNullOrEmpty(error))
            {
                return error;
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

        private string WriteAssets(
            IReadOnlyList<OptimizationImporterGateway.AssetState> assets,
            OptimizationImporterGateway.PlatformState platform,
            string undoName)
        {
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
                                out string error))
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

            return string.Empty;
        }

        private string VerifyAssets(
            IReadOnlyList<OptimizationImporterGateway.AssetState> assets,
            OptimizationImporterGateway.PlatformState platform)
        {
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
                        out string error))
                {
                    return error;
                }

                asset.postApplyFingerprint = postApplyFingerprint;
            }

            return string.Empty;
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
