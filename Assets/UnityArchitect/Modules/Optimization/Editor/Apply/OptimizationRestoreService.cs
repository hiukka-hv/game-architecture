using System;
using System.Collections.Generic;
using System.IO;

namespace UnityArchitect.Platforms.Unity.Optimization.Editor
{
    internal sealed class OptimizationRestoreService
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

        public IReadOnlyList<string> GetRestorePoints()
        {
            if (!Directory.Exists(RestoreDirectory))
            {
                return Array.Empty<string>();
            }

            string[] candidates;
            try
            {
                candidates = Directory.GetFiles(
                    RestoreDirectory,
                    "*.json",
                    SearchOption.TopDirectoryOnly);
            }
            catch (Exception)
            {
                return Array.Empty<string>();
            }

            Array.Sort(candidates, StringComparer.OrdinalIgnoreCase);
            Array.Reverse(candidates);
            var paths = new List<string>(candidates.Length);
            for (int index = 0; index < candidates.Length; index++)
            {
                string path = NormalizePath(candidates[index]);
                if (_gateway.TryReadRestorePoint(
                        path,
                        out OptimizationImporterGateway.RestorePointState
                            restorePoint,
                        out string ignoredReadError) &&
                    !restorePoint.isRestored)
                {
                    paths.Add(path);
                }
            }

            return paths;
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
            if (!_gateway.IsEditorReady(out string editorError))
            {
                return Result(
                    OptimizationModels.OptimizationApplyStatus.RejectedStale,
                    0,
                    restorePointPath,
                    editorError);
            }

            if (!_gateway.TryReadRestorePoint(
                    restorePointPath,
                    out OptimizationImporterGateway.RestorePointState
                        restorePoint,
                    out string readError))
            {
                return Result(
                    OptimizationModels.OptimizationApplyStatus.RejectedStale,
                    0,
                    restorePointPath,
                    readError);
            }

            if (restorePoint.isRestored)
            {
                return Result(
                    OptimizationModels.OptimizationApplyStatus.RejectedStale,
                    0,
                    restorePointPath,
                    "The restore or recovery point was already used.");
            }

            if (!TryPreflightRestore(
                    restorePoint,
                    out List<OptimizationImporterGateway.AssetState>
                        compensation,
                    out string preflightError))
            {
                return Result(
                    OptimizationModels.OptimizationApplyStatus.RejectedStale,
                    0,
                    restorePointPath,
                    preflightError);
            }

            string operationError = string.Empty;
            try
            {
                using (OptimizationAssetPostprocessor.Suppress(
                           GetAssetPaths(compensation)))
                {
                    for (int index = 0;
                         index < restorePoint.assets.Count;
                         index++)
                    {
                        if (!_gateway.TryWriteAsset(
                                restorePoint.assets[index],
                                restorePoint.platform,
                                OptimizationImporterGateway
                                    .StoredValueSelection.Before,
                                false,
                                "Restore Optimization Import Settings",
                                out string ignoredPath,
                                out operationError))
                        {
                            break;
                        }
                    }
                }
            }
            catch (Exception exception)
            {
                operationError = "Restore import failed: " +
                                 exception.Message;
            }

            if (string.IsNullOrEmpty(operationError))
            {
                for (int index = 0;
                     index < restorePoint.assets.Count;
                     index++)
                {
                    OptimizationImporterGateway.AssetState asset =
                        restorePoint.assets[index];
                    if (!_gateway.TryVerifyAsset(
                            asset,
                            restorePoint.platform,
                            OptimizationImporterGateway.StoredValueSelection
                                .Before,
                            false,
                            string.Empty,
                            out string ignoredFingerprint,
                            out operationError))
                    {
                        break;
                    }
                }
            }

            if (string.IsNullOrEmpty(operationError))
            {
                restorePoint.isRestored = true;
                restorePoint.restoredAtUtc = DateTime.UtcNow.ToString("O");
                if (!_gateway.TryWriteRestorePointAtomically(
                        restorePointPath,
                        restorePoint,
                        out operationError))
                {
                    restorePoint.isRestored = false;
                    restorePoint.restoredAtUtc = string.Empty;
                }
            }

            if (string.IsNullOrEmpty(operationError))
            {
                return Result(
                    OptimizationModels.OptimizationApplyStatus.Succeeded,
                    restorePoint.assets.Count,
                    restorePointPath,
                    $"Restored {restorePoint.assets.Count} importer(s).");
            }

            bool rolledBack = TryCompensate(
                compensation,
                restorePoint.platform,
                out string rollbackError);
            string message = "Restore failed: " + operationError;
            if (!string.IsNullOrEmpty(rollbackError))
            {
                message += " Compensation: " + rollbackError;
            }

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

        internal bool TryCreatePreparedRestorePoint(
            OptimizationModels.OptimizationPlan plan,
            List<OptimizationImporterGateway.AssetState> assets,
            out OptimizationImporterGateway.RestorePointState restorePoint,
            out string path,
            out string error)
        {
            restorePoint = null;
            path = string.Empty;
            error = string.Empty;
            if (plan == null || plan.Platform == null || assets == null ||
                assets.Count == 0)
            {
                error = "Cannot prepare an empty importer transaction.";
                return false;
            }

            restorePoint = new OptimizationImporterGateway.RestorePointState
            {
                transactionId = Guid.NewGuid().ToString("N"),
                createdAtUtc = DateTime.UtcNow.ToString("O"),
                configGuid = plan.ConfigGuid ?? string.Empty,
                configFingerprint = plan.ConfigFingerprint ?? string.Empty,
                isCommitted = false,
                isRestored = false,
                platform = OptimizationImporterGateway.PlatformState
                    .FromDescriptor(plan.Platform),
                assets = assets
            };
            path = CreateRestorePointPath();
            if (_gateway.TryWriteRestorePointAtomically(
                    path,
                    restorePoint,
                    out error))
            {
                return true;
            }

            restorePoint = null;
            path = string.Empty;
            return false;
        }

        internal bool TryCommitRestorePoint(
            string path,
            OptimizationImporterGateway.RestorePointState restorePoint,
            out string error)
        {
            if (restorePoint == null)
            {
                error = "Cannot commit a null restore point.";
                return false;
            }

            restorePoint.isCommitted = true;
            restorePoint.committedAtUtc = DateTime.UtcNow.ToString("O");
            restorePoint.failureMessage = string.Empty;
            if (_gateway.TryWriteRestorePointAtomically(
                    path,
                    restorePoint,
                    out error))
            {
                return true;
            }

            restorePoint.isCommitted = false;
            restorePoint.committedAtUtc = string.Empty;
            return false;
        }

        internal void MarkRestorePointFailed(
            string path,
            OptimizationImporterGateway.RestorePointState restorePoint,
            string failureMessage,
            bool rolledBack)
        {
            if (restorePoint == null || string.IsNullOrEmpty(path))
            {
                return;
            }

            restorePoint.isCommitted = false;
            restorePoint.committedAtUtc = string.Empty;
            restorePoint.isRestored = rolledBack;
            restorePoint.restoredAtUtc = rolledBack
                ? DateTime.UtcNow.ToString("O")
                : string.Empty;
            restorePoint.failureMessage = failureMessage ?? string.Empty;
            _gateway.TryWriteRestorePointAtomically(
                path,
                restorePoint,
                out string ignoredError);
        }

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

                var currentAsset = new OptimizationImporterGateway.AssetState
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
                    OptimizationImporterGateway.PropertyState storedProperty =
                        storedAsset.properties[propertyIndex];
                    if (!_gateway.TryReadProperty(
                            resolved.Importer,
                            storedProperty.Property,
                            storedProperty.Scope,
                            restorePoint.platform,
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

                    currentAsset.properties.Add(
                        new OptimizationImporterGateway.PropertyState
                        {
                            property = storedProperty.property,
                            scope = storedProperty.scope,
                            beforeValue = OptimizationImporterGateway
                                .ValueState.FromModel(currentValue),
                            afterValue = OptimizationImporterGateway
                                .ValueState.FromModel(currentValue)
                        });
                }

                compensation.Add(currentAsset);
            }

            return true;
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

        private static string CreateRestorePointPath()
        {
            string fileName =
                $"{DateTime.UtcNow:yyyyMMdd-HHmmss-fff}-" +
                $"{Guid.NewGuid():N}.json";
            return NormalizePath(Path.Combine(RestoreDirectory, fileName));
        }

        private static string NormalizePath(string path)
        {
            return string.IsNullOrEmpty(path)
                ? string.Empty
                : path.Replace('\\', '/');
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
