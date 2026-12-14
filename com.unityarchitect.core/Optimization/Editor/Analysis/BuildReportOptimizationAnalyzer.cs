using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEditor.Build.Reporting;

namespace UnityArchitect.Platforms.Unity.Optimization.Editor
{
    internal sealed class BuildReportOptimizationAnalyzer
    {
        private readonly OptimizationBuildReportStore _store;

        public BuildReportOptimizationAnalyzer()
            : this(new OptimizationBuildReportStore())
        {
        }

        internal BuildReportOptimizationAnalyzer(
            OptimizationBuildReportStore store)
        {
            _store = store ?? throw new ArgumentNullException(nameof(store));
        }

        internal OptimizationSizeSnapshot.BuildMeasurement Capture(
            OptimizationModels.PlatformDescriptor platform)
        {
            if (platform == null)
            {
                throw new ArgumentNullException(nameof(platform));
            }

            BuildReport liveReport = GetLatestReport();
            OptimizationBuildReportStore.StoredReport liveData = null;
            string liveError = string.Empty;
            if (liveReport != null)
            {
                if (IsVerifiedPlayerReport(liveReport))
                {
                    TryCreateStoredReport(
                        liveReport,
                        out liveData,
                        out liveError);
                    if (liveData != null &&
                        liveData.target == (int)platform.Target)
                    {
                        return CreateMeasurement(
                            liveData,
                            true,
                            "Current in-memory Player BuildReport",
                            "Measured from the latest successful Player " +
                            "build for the active target.");
                    }
                }
                else
                {
                    liveError = "The latest in-memory report could not be " +
                                "verified as a Player build.";
                }
            }

            return CaptureFromStore(platform, liveData, liveError);
        }

        private OptimizationSizeSnapshot.BuildMeasurement CaptureFromStore(
            OptimizationModels.PlatformDescriptor platform,
            OptimizationBuildReportStore.StoredReport liveData,
            string liveError)
        {
            if (_store.TryRead(
                    platform.Target,
                    out OptimizationBuildReportStore.StoredReport stored,
                    out string storeError))
            {
                return CreateMeasurement(
                    stored,
                    true,
                    "Stored last successful BuildReport",
                    "Measured from the last successful stored build for " +
                    "the active target.");
            }

            if (liveData != null)
            {
                return CreateMeasurement(
                    liveData,
                    false,
                    "Current in-memory Player BuildReport",
                    $"The latest successful Player report is for " +
                    $"{(BuildTarget)liveData.target}, not " +
                    $"{platform.DisplayName}. Build the active target to " +
                    "measure its packed size.");
            }

            string status = !string.IsNullOrEmpty(liveError)
                ? liveError
                : storeError;
            if (string.IsNullOrEmpty(status))
            {
                status = "No successful BuildReport is available for " +
                         platform.DisplayName + ".";
            }

            return OptimizationSizeSnapshot.BuildMeasurement.Unavailable(
                platform.Target,
                platform.Group,
                status);
        }

        internal static bool TryCreateStoredReport(
            BuildReport report,
            out OptimizationBuildReportStore.StoredReport stored,
            out string error)
        {
            stored = null;
            error = string.Empty;
            if (report == null)
            {
                error = "BuildReport is unavailable.";
                return false;
            }

            try
            {
                BuildSummary summary = report.summary;
                if (summary.result != BuildResult.Succeeded)
                {
                    error = "The latest BuildReport was not successful.";
                    return false;
                }

                DateTime endedAtUtc = ToUtc(summary.buildEndedAt);
                var packedByPath = new Dictionary<string, long>(
                    StringComparer.OrdinalIgnoreCase);
                bool hasPackedAssetDetails = CollectPackedBytes(report, packedByPath);
                BuildTargetGroup group =
                    BuildPipeline.GetBuildTargetGroup(summary.platform);
                stored = new OptimizationBuildReportStore.StoredReport
                {
                    schemaVersion =
                        OptimizationBuildReportStore.CurrentSchemaVersion,
                    succeeded = true,
                    hasPackedAssetDetails = hasPackedAssetDetails,
                    target = (int)summary.platform,
                    group = (int)group,
                    targetName = summary.platform.ToString(),
                    buildEndedAtUtcTicks = endedAtUtc.Ticks,
                    totalBytes = ToLongSaturated(summary.totalSize),
                    outputPath = summary.outputPath ?? string.Empty,
                    assets = ToSortedAssets(packedByPath)
                };
                return true;
            }
            catch (Exception exception)
            {
                error = "Could not read packed data from BuildReport: " +
                        exception.Message;
                stored = null;
                return false;
            }
        }

        /// <summary>Sums packed bytes per project asset path; false when any packed entry could not be read.</summary>
        private static bool CollectPackedBytes(BuildReport report, Dictionary<string, long> packedByPath)
        {
            PackedAssets[] packedAssets = report.packedAssets;
            if (packedAssets == null || packedAssets.Length == 0)
            {
                return false;
            }

            bool hasPackedAssetDetails = true;
            for (int packIndex = 0;
                 packIndex < packedAssets.Length;
                 packIndex++)
            {
                if (packedAssets[packIndex] == null)
                {
                    hasPackedAssetDetails = false;
                    continue;
                }

                PackedAssetInfo[] contents =
                    packedAssets[packIndex].contents;
                if (contents == null)
                {
                    hasPackedAssetDetails = false;
                    continue;
                }

                for (int itemIndex = 0;
                     itemIndex < contents.Length;
                     itemIndex++)
                {
                    PackedAssetInfo info = contents[itemIndex];
                    string path = ResolveAssetPath(info);
                    if (string.IsNullOrEmpty(path) ||
                        !path.StartsWith(
                            "Assets/",
                            StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    long bytes = ToLongSaturated(info.packedSize);
                    packedByPath.TryGetValue(path, out long current);
                    packedByPath[path] = AddSaturated(current, bytes);
                }
            }

            return hasPackedAssetDetails;
        }

        private static List<OptimizationBuildReportStore.StoredAsset> ToSortedAssets(
            Dictionary<string, long> packedByPath)
        {
            var assets = new List<
                OptimizationBuildReportStore.StoredAsset>();
            foreach (KeyValuePair<string, long> pair in packedByPath)
            {
                assets.Add(new OptimizationBuildReportStore.StoredAsset
                {
                    assetPath = pair.Key,
                    packedBytes = pair.Value
                });
            }

            assets.Sort((left, right) => string.Compare(
                left.assetPath,
                right.assetPath,
                StringComparison.OrdinalIgnoreCase));
            return assets;
        }

        private static OptimizationSizeSnapshot.BuildMeasurement
            CreateMeasurement(
                OptimizationBuildReportStore.StoredReport stored,
                bool matchesTarget,
                string sourceLabel,
                string status)
        {
            if (!stored.hasPackedAssetDetails)
            {
                status += " Packed asset details are unavailable; use " +
                          "BuildOptions.DetailedBuildReport for per-asset " +
                          "measurement.";
            }

            var packedByPath = new Dictionary<string, long>(
                StringComparer.OrdinalIgnoreCase);
            for (int index = 0; index < stored.assets.Count; index++)
            {
                OptimizationBuildReportStore.StoredAsset asset =
                    stored.assets[index];
                packedByPath[asset.assetPath] = asset.packedBytes;
            }

            return new OptimizationSizeSnapshot.BuildMeasurement(
                true,
                matchesTarget,
                stored.hasPackedAssetDetails,
                (BuildTarget)stored.target,
                (BuildTargetGroup)stored.group,
                new DateTime(
                    stored.buildEndedAtUtcTicks,
                    DateTimeKind.Utc),
                stored.totalBytes,
                stored.outputPath,
                sourceLabel,
                status,
                packedByPath);
        }

        private static BuildReport GetLatestReport()
        {
            try
            {
                MethodInfo method = typeof(BuildReport).GetMethod(
                    "GetLatestReport",
                    BindingFlags.Public | BindingFlags.Static);
                return method?.Invoke(null, null) as BuildReport;
            }
            catch (Exception)
            {
                return null;
            }
        }

        private static bool IsVerifiedPlayerReport(BuildReport report)
        {
            try
            {
                object summary = report.summary;
                PropertyInfo property = summary.GetType().GetProperty(
                    "buildType",
                    BindingFlags.Public | BindingFlags.Instance);
                object buildType = property?.GetValue(summary, null);
                return buildType != null && string.Equals(
                    buildType.ToString(),
                    "Player",
                    StringComparison.OrdinalIgnoreCase);
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static string ResolveAssetPath(PackedAssetInfo info)
        {
            string path = OptimizationBuildReportStore.NormalizeAssetPath(
                info.sourceAssetPath);
            if (!string.IsNullOrEmpty(path))
            {
                return path;
            }

            string guid = info.sourceAssetGUID.ToString();
            return string.IsNullOrEmpty(guid)
                ? string.Empty
                : OptimizationBuildReportStore.NormalizeAssetPath(
                    AssetDatabase.GUIDToAssetPath(guid));
        }

        private static DateTime ToUtc(DateTime value)
        {
            if (value == default(DateTime))
            {
                return DateTime.UtcNow;
            }

            return value.Kind == DateTimeKind.Utc
                ? value
                : value.ToUniversalTime();
        }

        private static long ToLongSaturated(ulong value)
        {
            return value > long.MaxValue ? long.MaxValue : (long)value;
        }

        private static long AddSaturated(long left, long right)
        {
            if (left >= long.MaxValue - right)
            {
                return long.MaxValue;
            }

            return left + right;
        }
    }
}
