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
        public const string RefreshImportMarkerPath =
            "Library/UnityArchitect/Architecture/refresh.imported";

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

            WriteAllTextAtomically(
                ManifestPath,
                JsonUtility.ToJson(manifest, true));

            return manifest;
        }

        private static void WriteAllTextAtomically(
            string path,
            string content)
        {
            string temporaryPath = path + ".tmp-" +
                                   System.Guid.NewGuid().ToString("N");
            try
            {
                File.WriteAllText(temporaryPath, content);
                if (File.Exists(path))
                {
                    File.Replace(
                        temporaryPath,
                        path,
                        path + ".bak",
                        true);
                    if (File.Exists(path + ".bak"))
                    {
                        File.Delete(path + ".bak");
                    }
                }
                else
                {
                    File.Move(temporaryPath, path);
                }
            }
            finally
            {
                if (File.Exists(temporaryPath))
                {
                    File.Delete(temporaryPath);
                }
            }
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
                DeleteImportMarker();
                Debug.LogWarning(
                    "Ignored an empty architecture manifest " +
                    "refresh request.");
                return;
            }

            if (!ImportMarkerMatches(requestToken))
            {
                WriteImportMarker(requestToken);

                try
                {
                    AssetDatabase.Refresh(
                        ImportAssetOptions.ForceSynchronousImport);
                }
                catch
                {
                    DeleteImportMarkerIfUnchanged(requestToken);
                    throw;
                }

                return;
            }

            if (EditorUtility.scriptCompilationFailed)
            {
                return;
            }

            ExportForAutomation();
            DeleteRefreshRequestIfUnchanged(
                requestToken);
            DeleteImportMarkerIfUnchanged(requestToken);
        }

        private static bool ImportMarkerMatches(string requestToken)
        {
            return File.Exists(RefreshImportMarkerPath) &&
                   string.Equals(
                       File.ReadAllText(RefreshImportMarkerPath),
                       requestToken,
                       System.StringComparison.Ordinal);
        }

        private static void WriteImportMarker(string requestToken)
        {
            string directory =
                Path.GetDirectoryName(RefreshImportMarkerPath);

            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            File.WriteAllText(
                RefreshImportMarkerPath,
                requestToken);
        }

        private static void DeleteImportMarkerIfUnchanged(
            string requestToken)
        {
            if (ImportMarkerMatches(requestToken))
            {
                DeleteImportMarker();
            }
        }

        private static void DeleteImportMarker()
        {
            if (File.Exists(RefreshImportMarkerPath))
            {
                File.Delete(RefreshImportMarkerPath);
            }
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
