using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityArchitect.Platforms.Unity.Scene.Editor;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEngine;

namespace Game.Editor
{
    /// <summary>
    /// Makes a project that installs the shell runnable without manual steps. Once per editor load it puts the
    /// shell's Bootstrap scene first in Build Settings when no enabled Bootstrap scene is there, syncs Addressables
    /// when they drift from the manifests, and imports TMP Essential Resources when they are missing. A project
    /// that is already set up is left untouched.
    /// </summary>
    [InitializeOnLoad]
    internal static class ShellProjectSetup
    {
        internal const string BootstrapSceneGuid = "f4979db23342ad740b09c57db62b27ec";

        static ShellProjectSetup()
        {
            EditorApplication.delayCall += RunWhenIdle;
        }

        private static void RunWhenIdle()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                return;
            }

            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                EditorApplication.delayCall += RunWhenIdle;
                return;
            }

            var changes = new List<string>();
            AddBootstrapScene(changes);
            // The shell's Addressables list a TMP Essentials shader, and the import finishes later, so the sync
            // waits for it and runs again then.
            if (!ImportTextMeshProEssentials(changes))
            {
                SyncAddressables(changes);
            }

            if (changes.Count > 0)
            {
                Debug.Log("Unity Architect project setup:\n" + string.Join("\n", changes));
            }
        }

        internal static void AddBootstrapScene(List<string> changes)
        {
            if (SceneCatalogEditorUtility.FindBootstrapScene(out string _) != null)
            {
                return;
            }

            string path = AssetDatabase.GUIDToAssetPath(BootstrapSceneGuid);
            if (string.IsNullOrEmpty(path))
            {
                return;
            }

            EditorBuildSettings.scenes = WithBootstrapFirst(EditorBuildSettings.scenes, path);
            changes.Add($"Build Settings: {path} added as the first scene");
        }

        /// <summary>Puts the Bootstrap scene first and enabled, keeping every other scene in its order.</summary>
        internal static EditorBuildSettingsScene[] WithBootstrapFirst(EditorBuildSettingsScene[] scenes, string path)
        {
            var result = new List<EditorBuildSettingsScene> { new EditorBuildSettingsScene(path, true) };
            result.AddRange(scenes.Where(scene => scene.path != path));
            return result.ToArray();
        }

        private static void SyncAddressables(List<string> changes)
        {
            if (AddressableAssetSettingsDefaultObject.Settings != null && AddressablesSync.FindDrift().Count == 0)
            {
                return;
            }

            changes.AddRange(AddressablesSync.Sync().Select(change => "Addressables: " + change));
        }

        /// <summary>Starts the import when TMP Essentials are missing; returns whether it started.</summary>
        private static bool ImportTextMeshProEssentials(List<string> changes)
        {
            if (AssetDatabase.FindAssets("t:TMP_Settings").Length > 0)
            {
                return false;
            }

            AssetDatabase.importPackageCompleted += OnImportCompleted;
            TMP_PackageResourceImporter.ImportResources(true, false, false);
            changes.Add("TextMesh Pro Essential Resources importing; Addressables sync after it");
            return true;
        }

        private static void OnImportCompleted(string packageName)
        {
            AssetDatabase.importPackageCompleted -= OnImportCompleted;
            EditorApplication.delayCall += RunWhenIdle;
        }
    }
}
