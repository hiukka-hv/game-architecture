using System;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Optimization.Editor
{
    internal sealed class OptimizationBuildReportPostprocessor :
        IPostprocessBuildWithReport
    {
        private const int FinalizationCheckLimit = 8;

        public int callbackOrder => 1000;

        public void OnPostprocessBuild(BuildReport report)
        {
            try
            {
                CaptureWhenFinalized(report, FinalizationCheckLimit);
            }
            catch (Exception exception)
            {
                Debug.LogWarning(
                    "Unity Architect Optimizer could not process the " +
                    "BuildReport. The player build remains unchanged. " +
                    exception.Message);
            }
        }

        private static void CaptureWhenFinalized(
            BuildReport report,
            int remainingChecks)
        {
            if (report == null)
            {
                return;
            }

            BuildResult result = report.summary.result;
            if (result == BuildResult.Succeeded)
            {
                CaptureSuccessfulReport(report);
                return;
            }

            if (result != BuildResult.Unknown || remainingChecks <= 0)
            {
                if (result == BuildResult.Unknown)
                {
                    Debug.LogWarning(
                        "Unity Architect Optimizer could not verify the " +
                        "final Player build result, so it preserved the " +
                        "previous successful size report.");
                }

                return;
            }

            EditorApplication.delayCall += () =>
            {
                try
                {
                    CaptureWhenFinalized(report, remainingChecks - 1);
                }
                catch (Exception exception)
                {
                    Debug.LogWarning(
                        "Unity Architect Optimizer could not finalize the " +
                        "BuildReport capture. The player build remains " +
                        "unchanged. " + exception.Message);
                }
            };
        }

        private static void CaptureSuccessfulReport(BuildReport report)
        {
            if (report == null ||
                report.summary.result != BuildResult.Succeeded)
            {
                return;
            }

            if (!BuildReportOptimizationAnalyzer.TryCreateStoredReport(
                    report,
                    out OptimizationBuildReportStore.StoredReport stored,
                    out string captureError))
            {
                Debug.LogWarning(
                    "Unity Architect Optimizer did not capture the " +
                    "successful BuildReport: " + captureError);
                return;
            }

            var store = new OptimizationBuildReportStore();
            if (!store.TryWrite(stored, out string storeError))
            {
                Debug.LogWarning(
                    "Unity Architect Optimizer did not persist the " +
                    "successful BuildReport: " + storeError);
            }
        }
    }
}
