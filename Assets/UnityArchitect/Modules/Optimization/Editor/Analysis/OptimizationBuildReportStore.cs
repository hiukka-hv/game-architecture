using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Optimization.Editor
{
    internal sealed class OptimizationBuildReportStore
    {
        internal const int CurrentSchemaVersion = 1;

        [Serializable]
        internal sealed class StoredAsset
        {
            public string assetPath = string.Empty;
            public long packedBytes;
        }

        [Serializable]
        internal sealed class StoredReport
        {
            public int schemaVersion = CurrentSchemaVersion;
            public bool succeeded = true;
            public bool hasPackedAssetDetails;
            public int target;
            public int group;
            public string targetName = string.Empty;
            public long buildEndedAtUtcTicks;
            public long totalBytes;
            public string outputPath = string.Empty;
            public List<StoredAsset> assets = new List<StoredAsset>();
        }

        private readonly string _directoryPath;

        public OptimizationBuildReportStore()
            : this(GetDefaultDirectory())
        {
        }

        internal OptimizationBuildReportStore(string directoryPath)
        {
            if (string.IsNullOrWhiteSpace(directoryPath))
            {
                throw new ArgumentException(
                    "A report directory is required.",
                    nameof(directoryPath));
            }

            _directoryPath = directoryPath;
        }

        internal bool TryWrite(StoredReport report, out string error)
        {
            error = string.Empty;
            if (!TryValidate(report, null, out error))
            {
                return false;
            }

            string destination = GetReportPath((BuildTarget)report.target);
            string temporary = destination + "." +
                               Guid.NewGuid().ToString("N") + ".tmp";
            string backup = destination + ".bak";

            try
            {
                Directory.CreateDirectory(_directoryPath);
                string json = JsonUtility.ToJson(report, true);
                File.WriteAllText(
                    temporary,
                    json,
                    new UTF8Encoding(false));

                if (File.Exists(destination))
                {
                    TryDelete(backup);
                    File.Replace(temporary, destination, backup);
                    TryDelete(backup);
                }
                else
                {
                    File.Move(temporary, destination);
                }

                return true;
            }
            catch (Exception exception)
            {
                error = "Could not persist the optimization BuildReport: " +
                        exception.Message;
                return false;
            }
            finally
            {
                TryDelete(temporary);
            }
        }

        internal bool TryRead(
            BuildTarget expectedTarget,
            out StoredReport report,
            out string error)
        {
            report = null;
            error = string.Empty;
            string path = GetReportPath(expectedTarget);
            if (!File.Exists(path))
            {
                error = "No successful stored BuildReport exists for " +
                        expectedTarget + ".";
                return false;
            }

            try
            {
                string json = File.ReadAllText(path, Encoding.UTF8);
                report = JsonUtility.FromJson<StoredReport>(json);
                if (!TryValidate(report, expectedTarget, out error))
                {
                    report = null;
                    return false;
                }

                return true;
            }
            catch (Exception exception)
            {
                error = "Could not read the stored optimization " +
                        "BuildReport: " + exception.Message;
                report = null;
                return false;
            }
        }

        internal string GetReportPath(BuildTarget target)
        {
            return Path.Combine(
                _directoryPath,
                ((int)target).ToString(CultureInfo.InvariantCulture) +
                ".json");
        }

        internal static bool TryValidate(
            StoredReport report,
            BuildTarget? expectedTarget,
            out string error)
        {
            error = string.Empty;
            if (report == null)
            {
                error = "Stored BuildReport data is missing.";
                return false;
            }

            if (report.schemaVersion != CurrentSchemaVersion)
            {
                error = "Stored BuildReport schema is unsupported.";
                return false;
            }

            if (!report.succeeded)
            {
                error = "Stored BuildReport did not represent a successful " +
                        "build.";
                return false;
            }

            if (expectedTarget.HasValue &&
                report.target != (int)expectedTarget.Value)
            {
                error = "Stored BuildReport target does not match the " +
                        "requested target.";
                return false;
            }

            BuildTarget target = (BuildTarget)report.target;
            BuildTargetGroup group = (BuildTargetGroup)report.group;
            if (!Enum.IsDefined(typeof(BuildTarget), target) ||
                target == BuildTarget.NoTarget ||
                !Enum.IsDefined(typeof(BuildTargetGroup), group) ||
                group == BuildTargetGroup.Unknown ||
                BuildPipeline.GetBuildTargetGroup(target) != group)
            {
                error = "Stored BuildReport target metadata is invalid.";
                return false;
            }

            if (report.totalBytes < 0L ||
                report.buildEndedAtUtcTicks < DateTime.MinValue.Ticks ||
                report.buildEndedAtUtcTicks > DateTime.MaxValue.Ticks)
            {
                error = "Stored BuildReport contains invalid size or time " +
                        "data.";
                return false;
            }

            return TryValidateAssets(report, out error);
        }

        private static bool TryValidateAssets(StoredReport report, out string error)
        {
            error = string.Empty;
            if (report.assets == null)
            {
                error = "Stored BuildReport asset data is missing.";
                return false;
            }

            var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int index = 0; index < report.assets.Count; index++)
            {
                StoredAsset asset = report.assets[index];
                string path = NormalizeAssetPath(asset?.assetPath);
                if (asset == null || string.IsNullOrEmpty(path) ||
                    !path.StartsWith(
                        "Assets/",
                        StringComparison.OrdinalIgnoreCase) ||
                    asset.packedBytes < 0L || !paths.Add(path))
                {
                    error = "Stored BuildReport contains invalid packed " +
                            "asset data.";
                    return false;
                }
            }

            return true;
        }

        internal static string NormalizeAssetPath(string value)
        {
            return (value ?? string.Empty).Replace('\\', '/').Trim();
        }

        private static string GetDefaultDirectory()
        {
            string projectDirectory = Path.GetDirectoryName(
                Application.dataPath);
            if (string.IsNullOrEmpty(projectDirectory))
            {
                projectDirectory = Directory.GetCurrentDirectory();
            }

            return Path.Combine(
                projectDirectory,
                "Library",
                "UnityArchitect",
                "Optimization",
                "SizeReports");
        }

        private static void TryDelete(string path)
        {
            try
            {
                if (!string.IsNullOrEmpty(path) && File.Exists(path))
                {
                    File.Delete(path);
                }
            }
            catch (Exception)
            {
            }
        }
    }
}
