using System;
using System.Collections.Generic;
using UnityEditor;

namespace UnityArchitect.Platforms.Unity.Optimization.Editor
{
    internal sealed partial class OptimizationApplyService
    {
        private OptimizationModels.OptimizationApplyResult RollBackAndReport(
            IReadOnlyList<OptimizationImporterGateway.AssetState> assets,
            OptimizationImporterGateway.PlatformState platform,
            string restorePointPath,
            OptimizationImporterGateway.RestorePointState restorePoint,
            string operationError)
        {
            bool rolledBack = TryRollback(assets, platform, out string rollbackError);
            string message = "Optimization apply failed: " + operationError;

            if (!string.IsNullOrEmpty(rollbackError))
            {
                message += " Rollback: " + rollbackError;
            }

            _restoreService.MarkRestorePointFailed(restorePointPath, restorePoint, message, rolledBack);
            return Result(
                rolledBack
                    ? OptimizationModels.OptimizationApplyStatus.FailedRolledBack
                    : OptimizationModels.OptimizationApplyStatus.FailedRollbackIncomplete,
                0,
                restorePointPath,
                message);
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
    }
}
