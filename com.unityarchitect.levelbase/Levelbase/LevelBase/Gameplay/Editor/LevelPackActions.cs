using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using UnityArchitect.Platforms.Unity.LevelFlow;
using UnityEditor;
using UnityEngine;

namespace Game.Gameplay.Editor
{
    /// <summary>One level of a pack: the level's address and its level data JSON.</summary>
    [Serializable]
    public sealed class LevelPackEntry
    {
        public string address = string.Empty;
        public string data = string.Empty;
    }

    /// <summary>Every level of a catalog in one JSON file.</summary>
    [Serializable]
    public sealed class LevelPack
    {
        public List<LevelPackEntry> levels = new List<LevelPackEntry>();
    }

    /// <summary>What a pack import did: levels written, and addresses with no level or that failed.</summary>
    public sealed class LevelPackImportResult
    {
        public int Applied { get; internal set; }
        public List<string> Missing { get; } = new List<string>();
        public List<string> Failed { get; } = new List<string>();
    }

    /// <summary>
    /// Exports and imports a level pack: the level data of many levels, keyed by address, in one JSON file. Import
    /// writes each level prefab directly (saved; there is no undo). Stateless; editor main thread only.
    /// </summary>
    public static class LevelPackActions
    {
        /// <summary>The pack of the given level roots, in order; roots without level data are left out.</summary>
        public static string Export(IEnumerable<(string Address, GameObject Root)> levels)
        {
            var pack = new LevelPack();
            foreach ((string address, GameObject root) in levels)
            {
                if (LevelEditorActions.HasLevelData(root))
                {
                    pack.levels.Add(new LevelPackEntry { address = address, data = LevelData.Export(root) });
                }
            }

            return JsonUtility.ToJson(pack, true);
        }

        /// <summary>Applies each entry of the pack to the root <paramref name="rootOf"/> gives for its address.</summary>
        public static async Task<LevelPackImportResult> ImportAsync(string json, Func<string, GameObject> rootOf,
            Action<GameObject> applied = null)
        {
            LevelPack pack = JsonUtility.FromJson<LevelPack>(json);
            if (pack?.levels == null)
            {
                throw new ArgumentException("The file is not a level pack.", nameof(json));
            }

            var result = new LevelPackImportResult();
            foreach (LevelPackEntry entry in pack.levels)
            {
                GameObject root = rootOf(entry.address);
                if (root == null)
                {
                    result.Missing.Add(entry.address);
                    continue;
                }

                LevelDataImportResult level = await LevelData.ImportAsync(root, entry.data);
                if (!level.Succeeded)
                {
                    result.Failed.Add($"{entry.address}: {string.Join("; ", level.Errors)}");
                    continue;
                }

                applied?.Invoke(root);
                result.Applied++;
            }

            return result;
        }

        /// <summary>Asks for a file and writes every level of the catalog to it.</summary>
        public static void ExportPack(LevelCatalog catalog)
        {
            string path = EditorUtility.SaveFilePanel("Export Level Pack", string.Empty, catalog.name, "json");
            if (string.IsNullOrEmpty(path))
            {
                return;
            }

            var levels = new List<(string, GameObject)>();
            for (int number = 1; number <= catalog.Count; number++)
            {
                string address = catalog.AddressAt(number);
                levels.Add((address, LevelEditorActions.PrefabAt(address)));
            }

            try
            {
                File.WriteAllText(path, Export(levels));
                Debug.Log($"Exported {levels.Count} levels of '{catalog.name}' to {path}.", catalog);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception, catalog);
            }
        }

        /// <summary>Asks for a pack file and writes each of its levels into the level prefab at that address.</summary>
        public static async void ImportPack()
        {
            string path = EditorUtility.OpenFilePanel("Import Level Pack", string.Empty, "json");
            if (string.IsNullOrEmpty(path))
            {
                return;
            }

            var opened = new Dictionary<GameObject, string>();
            try
            {
                LevelPackImportResult result = await ImportAsync(File.ReadAllText(path), address =>
                {
                    GameObject prefab = LevelEditorActions.PrefabAt(address);
                    if (prefab == null)
                    {
                        return null;
                    }

                    string asset = AssetDatabase.GetAssetPath(prefab);
                    GameObject contents = PrefabUtility.LoadPrefabContents(asset);
                    opened[contents] = asset;
                    return contents;
                }, root => PrefabUtility.SaveAsPrefabAsset(root, opened[root]));
                string summary = $"Imported {result.Applied} levels. Missing: {Join(result.Missing)}. " +
                    $"Failed: {Join(result.Failed)}.";
                if (result.Failed.Count > 0)
                {
                    Debug.LogError(summary);
                }
                else
                {
                    Debug.Log(summary);
                }
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
            }
            finally
            {
                foreach (GameObject contents in opened.Keys)
                {
                    PrefabUtility.UnloadPrefabContents(contents);
                }
            }
        }

        private static string Join(List<string> items) => items.Count == 0 ? "none" : string.Join(", ", items);
    }
}
