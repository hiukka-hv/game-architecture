using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Optimization.Editor
{
    public static partial class OptimizationModels
    {
        internal sealed class OptimizationApplyResult
        {
            public OptimizationApplyResult(
                OptimizationApplyStatus status,
                int appliedAssetCount,
                string restorePointPath,
                string message)
            {
                Status = status;
                AppliedAssetCount = appliedAssetCount;
                RestorePointPath = restorePointPath ?? string.Empty;
                Message = message ?? string.Empty;
            }

            public OptimizationApplyStatus Status { get; }
            public int AppliedAssetCount { get; }
            public string RestorePointPath { get; }
            public string Message { get; }
            public bool IsSuccess =>
                Status == OptimizationApplyStatus.Succeeded ||
                Status == OptimizationApplyStatus.NoChanges;
        }
    }
}
