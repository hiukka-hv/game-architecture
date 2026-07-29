using System.IO;
using UnityEditor;
using UnityEngine;

namespace Game.Editor
{
    public static class ArchitectureManifestExporter
    {
        public const string ManifestPath =
            "Library/UnityArchitect/Architecture/manifest.json";
        public const string RefreshRequestPath =
            "Library/UnityArchitect/Architecture/refresh.request";

        private const double RefreshPollIntervalSeconds = 0.5d;
        private const double RefreshFailureRetrySeconds = 5d;

        private static double _nextRefreshPollTime;

        internal static ArchitectureManifest Export()
        {
            ArchitectureManifest manifest =
                ArchitectureProjectAnalyzer.Analyze();
            string directory = Path.GetDirectoryName(ManifestPath);

            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            File.WriteAllText(
                ManifestPath,
                JsonUtility.ToJson(manifest, true));

            return manifest;
        }

        [InitializeOnLoadMethod]
        private static void ScheduleSchemaRefresh()
        {
            EditorApplication.delayCall -=
                RefreshOutdatedSchema;
            EditorApplication.delayCall +=
                RefreshOutdatedSchema;
            EditorApplication.update -=
                PollRefreshRequest;
            EditorApplication.update +=
                PollRefreshRequest;
        }

        [MenuItem(
            "Tools/Unity Architect/Architecture/Export Manifest")]
        public static void ExportForAutomation()
        {
            ArchitectureManifest manifest = Export();

            Debug.Log(
                $"Architecture manifest schema {manifest.SchemaVersion} " +
                $"exported to '{ManifestPath}' " +
                $"({manifest.ProjectFingerprint.Substring(0, 8)}).");
        }

        private static void RefreshOutdatedSchema()
        {
            if (EditorApplication.isCompiling ||
                EditorApplication.isUpdating ||
                EditorApplication.isPlayingOrWillChangePlaymode ||
                HasCurrentSchema())
            {
                return;
            }

            try
            {
                ExportForAutomation();
            }
            catch (System.Exception exception)
            {
                Debug.LogException(exception);
            }
        }

        private static void PollRefreshRequest()
        {
            double now = EditorApplication.timeSinceStartup;
            if (now < _nextRefreshPollTime)
            {
                return;
            }

            _nextRefreshPollTime =
                now + RefreshPollIntervalSeconds;

            if (EditorApplication.isCompiling ||
                EditorApplication.isUpdating ||
                EditorApplication.isPlayingOrWillChangePlaymode ||
                !File.Exists(RefreshRequestPath))
            {
                return;
            }

            try
            {
                ProcessRefreshRequest();
            }
            catch (System.Exception exception)
            {
                _nextRefreshPollTime =
                    now + RefreshFailureRetrySeconds;
                Debug.LogException(exception);
            }
        }

        private static void ProcessRefreshRequest()
        {
            string requestToken =
                File.ReadAllText(RefreshRequestPath);
            if (string.IsNullOrWhiteSpace(requestToken))
            {
                DeleteRefreshRequestIfUnchanged(
                    requestToken);
                Debug.LogWarning(
                    "Ignored an empty architecture manifest " +
                    "refresh request.");
                return;
            }

            ExportForAutomation();
            DeleteRefreshRequestIfUnchanged(
                requestToken);
        }

        private static void DeleteRefreshRequestIfUnchanged(
            string requestToken)
        {
            if (File.Exists(RefreshRequestPath) &&
                string.Equals(
                    File.ReadAllText(RefreshRequestPath),
                    requestToken,
                    System.StringComparison.Ordinal))
            {
                File.Delete(RefreshRequestPath);
            }
        }

        private static bool HasCurrentSchema()
        {
            if (!File.Exists(ManifestPath))
            {
                return false;
            }

            try
            {
                ArchitectureManifest manifest =
                    JsonUtility.FromJson<ArchitectureManifest>(
                        File.ReadAllText(ManifestPath));

                return manifest != null &&
                       manifest.SchemaVersion ==
                       ArchitectureManifest.CurrentSchemaVersion;
            }
            catch (System.Exception)
            {
                return false;
            }
        }
    }
}
