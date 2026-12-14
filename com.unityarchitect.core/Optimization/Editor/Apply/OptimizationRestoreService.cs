using System;
using System.Collections.Generic;
using System.IO;

namespace UnityArchitect.Platforms.Unity.Optimization.Editor
{
    internal sealed partial class OptimizationRestoreService
    {
        internal const string RestoreDirectory =
            "Library/UnityArchitect/Optimization/RestorePoints";

        private readonly OptimizationImporterGateway _gateway;

        public OptimizationRestoreService()
            : this(new OptimizationImporterGateway())
        {
        }

        internal OptimizationRestoreService(
            OptimizationImporterGateway gateway)
        {
            _gateway = gateway ??
                throw new ArgumentNullException(nameof(gateway));
        }

        public int RestoreLatest()
        {
            OptimizationModels.OptimizationApplyResult result =
                RestoreLatestResult();
            return result.IsSuccess ? result.AppliedAssetCount : 0;
        }

        public OptimizationModels.OptimizationApplyResult
            RestoreLatestResult()
        {
            IReadOnlyList<string> restorePoints = GetRestorePoints();
            if (restorePoints.Count == 0)
            {
                return Result(
                    OptimizationModels.OptimizationApplyStatus.NoChanges,
                    0,
                    string.Empty,
                    "No restore or recovery point is available.");
            }

            return RestoreResult(restorePoints[0]);
        }

        internal int Restore(string restorePointPath)
        {
            OptimizationModels.OptimizationApplyResult result =
                RestoreResult(restorePointPath);
            return result.IsSuccess ? result.AppliedAssetCount : 0;
        }

        internal OptimizationModels.OptimizationApplyResult RestoreResult(
            string restorePointPath)
        {
            if (!_gateway.IsEditorReady(out string rejection))
            {
                return Rejected(restorePointPath, rejection);
            }

            if (!_gateway.TryReadRestorePoint(
                    restorePointPath,
                    out OptimizationImporterGateway.RestorePointState restorePoint,
                    out rejection))
            {
                return Rejected(restorePointPath, rejection);
            }

            if (restorePoint.isRestored)
            {
                return Rejected(restorePointPath, "The restore or recovery point was already used.");
            }

            if (!TryPreflightRestore(
                    restorePoint,
                    out List<OptimizationImporterGateway.AssetState> compensation,
                    out rejection))
            {
                return Rejected(restorePointPath, rejection);
            }

            string operationError = WriteStoredValues(restorePoint, compensation);

            if (string.IsNullOrEmpty(operationError))
            {
                operationError = VerifyStoredValues(restorePoint);
            }

            if (string.IsNullOrEmpty(operationError))
            {
                operationError = MarkRestored(restorePointPath, restorePoint);
            }

            if (string.IsNullOrEmpty(operationError))
            {
                return Result(
                    OptimizationModels.OptimizationApplyStatus.Succeeded,
                    restorePoint.assets.Count,
                    restorePointPath,
                    $"Restored {restorePoint.assets.Count} importer(s).");
            }

            return CompensateAndReport(restorePointPath, restorePoint, compensation, operationError);
        }

        private static OptimizationModels.OptimizationApplyResult Rejected(string restorePointPath, string message)
        {
            return Result(OptimizationModels.OptimizationApplyStatus.RejectedStale, 0, restorePointPath, message);
        }

        /// <summary>Writes the stored "before" values back; returns the first error, or empty on success.</summary>
        private string WriteStoredValues(
            OptimizationImporterGateway.RestorePointState restorePoint,
            List<OptimizationImporterGateway.AssetState> compensation)
        {
            string error = string.Empty;

            try
            {
                using (OptimizationAssetPostprocessor.Suppress(GetAssetPaths(compensation)))
                {
                    for (int index = 0; index < restorePoint.assets.Count; index++)
                    {
                        if (!_gateway.TryWriteAsset(
                                restorePoint.assets[index],
                                restorePoint.platform,
                                OptimizationImporterGateway.StoredValueSelection.Before,
                                false,
                                "Restore Optimization Import Settings",
                                out string ignoredPath,
                                out error))
                        {
                            break;
                        }
                    }
                }
            }
            catch (Exception exception)
            {
                error = "Restore import failed: " + exception.Message;
            }

            return error;
        }

        private string VerifyStoredValues(OptimizationImporterGateway.RestorePointState restorePoint)
        {
            for (int index = 0; index < restorePoint.assets.Count; index++)
            {
                if (!_gateway.TryVerifyAsset(
                        restorePoint.assets[index],
                        restorePoint.platform,
                        OptimizationImporterGateway.StoredValueSelection.Before,
                        false,
                        string.Empty,
                        out string ignoredFingerprint,
                        out string error))
                {
                    return error;
                }
            }

            return string.Empty;
        }

        private string MarkRestored(string restorePointPath, OptimizationImporterGateway.RestorePointState restorePoint)
        {
            restorePoint.isRestored = true;
            restorePoint.restoredAtUtc = DateTime.UtcNow.ToString("O");

            if (_gateway.TryWriteRestorePointAtomically(restorePointPath, restorePoint, out string error))
            {
                return string.Empty;
            }

            restorePoint.isRestored = false;
            restorePoint.restoredAtUtc = string.Empty;
            return error;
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
