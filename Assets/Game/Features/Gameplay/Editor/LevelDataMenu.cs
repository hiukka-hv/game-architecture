using System;
using System.IO;
using System.Threading.Tasks;
using UnityArchitect.Platforms.Unity.LevelFlow;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Game.Gameplay.Editor
{
    /// <summary>
    /// Exports the level data of the selected level root to a JSON file and imports such a file back onto it, with
    /// undo. Works on scene objects and in Prefab Mode. Editor main thread only.
    /// </summary>
    internal static class LevelDataMenu
    {
        private const string ExportPath = "GameObject/Level Data/Export JSON...";
        private const string ImportPath = "GameObject/Level Data/Import JSON...";

        [MenuItem(ExportPath, true)]
        [MenuItem(ImportPath, true)]
        private static bool HasLevel() =>
            Selection.activeGameObject != null &&
            Selection.activeGameObject.GetComponentInChildren<ILevelDataParticipant>(true) != null;

        [MenuItem(ExportPath, false, 40)]
        private static void Export()
        {
            GameObject root = Selection.activeGameObject;
            string path = EditorUtility.SaveFilePanel("Export Level Data", string.Empty, root.name, "json");
            if (string.IsNullOrEmpty(path))
            {
                return;
            }

            try
            {
                File.WriteAllText(path, LevelData.Export(root));
                Debug.Log($"Exported the level data of '{root.name}' to {path}.", root);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception, root);
            }
        }

        [MenuItem(ImportPath, false, 41)]
        private static void Import()
        {
            GameObject root = Selection.activeGameObject;
            string path = EditorUtility.OpenFilePanel("Import Level Data", string.Empty, "json");
            if (!string.IsNullOrEmpty(path))
            {
                _ = ImportAsync(root, path);
            }
        }

        private static async Task ImportAsync(GameObject root, string path)
        {
            try
            {
                Undo.RegisterFullObjectHierarchyUndo(root, "Import Level Data");
                LevelDataImportResult result = await LevelData.ImportAsync(root, File.ReadAllText(path));
                MarkDirty(root);
                string summary = $"Imported {result.Applied} level data entries into '{root.name}'. " +
                    $"Unknown: {Join(result.UnknownKeys)}. Not in file: {Join(result.NotInFile)}.";
                if (result.Succeeded)
                {
                    Debug.Log(summary, root);
                }
                else
                {
                    Debug.LogError(summary + " Errors: " + string.Join("; ", result.Errors), root);
                }
            }
            catch (Exception exception)
            {
                Debug.LogException(exception, root);
            }
        }

        private static void MarkDirty(GameObject root)
        {
            foreach (Component component in root.GetComponentsInChildren<Component>(true))
            {
                if (component != null)
                {
                    EditorUtility.SetDirty(component);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(component);
                }
            }

            if (root.scene.IsValid())
            {
                EditorSceneManager.MarkSceneDirty(root.scene);
            }
        }

        private static string Join(System.Collections.Generic.List<string> keys) =>
            keys.Count == 0 ? "none" : string.Join(", ", keys);
    }
}
