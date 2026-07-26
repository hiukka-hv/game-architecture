using System.IO;
using UnityEditor;
using UnityEngine;

namespace Game.Editor
{
    public static class ArchitectureManifestExporter
    {
        public const string ManifestPath =
            "Library/UnityArchitect/Architecture/manifest.json";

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
