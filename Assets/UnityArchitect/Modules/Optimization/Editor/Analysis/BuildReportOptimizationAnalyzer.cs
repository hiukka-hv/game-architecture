using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor.Build.Reporting;

namespace UnityArchitect.Platforms.Unity.Optimization.Editor
{
    internal sealed class BuildReportOptimizationAnalyzer
    {
        public void Analyze(
            List<OptimizationModels.OptimizationFinding> findings)
        {
            if (findings == null)
            {
                return;
            }

            BuildReport report = GetLatestReport();
            if (report == null)
            {
                return;
            }

            long totalBytes = (long)report.summary.totalSize;
            findings.Add(new OptimizationModels.OptimizationFinding(
                "build.total-size",
                "Latest BuildReport",
                OptimizationModels.AssetKind.Build,
                OptimizationModels.FindingSeverity.Information,
                OptimizationModels.ChangeSafety.ManualAction,
                OptimizationModels.EvidenceKind.Measured,
                "Latest measured build output",
                $"Build target {report.summary.platform}; use packed asset " +
                "data to confirm which planned changes reach the build.",
                totalBytes,
                totalBytes));
        }

        private static BuildReport GetLatestReport()
        {
            MethodInfo method = typeof(BuildReport).GetMethod(
                "GetLatestReport",
                BindingFlags.Public | BindingFlags.Static);
            return method?.Invoke(null, null) as BuildReport;
        }
    }
}
