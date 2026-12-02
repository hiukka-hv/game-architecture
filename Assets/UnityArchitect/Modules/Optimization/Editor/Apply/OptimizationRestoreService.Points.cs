using System;
using System.Collections.Generic;
using System.IO;

namespace UnityArchitect.Platforms.Unity.Optimization.Editor
{
    internal sealed partial class OptimizationRestoreService
    {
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
    }
}
