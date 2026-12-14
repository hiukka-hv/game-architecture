using System;
using System.Collections.Generic;

namespace UnityArchitect.Platforms.Unity.Optimization.Editor
{
    internal sealed partial class OptimizationRestoreService
    {
        private OptimizationModels.OptimizationApplyResult CompensateAndReport(
            string restorePointPath,
            OptimizationImporterGateway.RestorePointState restorePoint,
            List<OptimizationImporterGateway.AssetState> compensation,
            string operationError)
        {
            bool rolledBack = TryCompensate(compensation, restorePoint.platform, out string rollbackError);
            string message = "Restore failed: " + operationError;

            if (!string.IsNullOrEmpty(rollbackError))
            {
                message += " Compensation: " + rollbackError;
            }

            return Result(
                rolledBack
                    ? OptimizationModels.OptimizationApplyStatus.FailedRolledBack
                    : OptimizationModels.OptimizationApplyStatus.FailedRollbackIncomplete,
                0,
                restorePointPath,
                message);
        }

        private bool TryCompensate(
            IReadOnlyList<OptimizationImporterGateway.AssetState> states,
            OptimizationImporterGateway.PlatformState platform,
            out string error)
        {
            var failures = new List<string>();
            try
            {
                using (OptimizationAssetPostprocessor.Suppress(
                           GetAssetPaths(states)))
                {
                    for (int index = 0; index < states.Count; index++)
                    {
                        if (!_gateway.TryWriteAsset(
                                states[index],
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

            for (int index = 0; index < states.Count; index++)
            {
                OptimizationImporterGateway.AssetState state = states[index];
                if (!_gateway.TryVerifyAsset(
                        state,
                        platform,
                        OptimizationImporterGateway.StoredValueSelection
                            .Before,
                        false,
                        state.preApplyFingerprint,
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
