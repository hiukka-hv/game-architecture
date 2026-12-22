using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityArchitect.Platforms.Unity.LevelFlow;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Game.Gameplay.Editor
{
    /// <summary>
    /// The level authoring commands shared by the Levels window and the level prefab panel: find modes and their
    /// levels, add a prefab to a catalog (making it Addressable), open, play, and export or import level data JSON. Stateless; editor main thread only.
    /// </summary>
    [InitializeOnLoad]
    public static class LevelEditorActions
    {
        private const string LevelsProperty = "levels";

        // Lookups run on every Inspector repaint, so they are cached until the project or Addressables change.
        private static List<LevelModeDefinition> _modes;
        private static Dictionary<string, string> _pathByAddress;

        static LevelEditorActions()
        {
            EditorApplication.projectChanged += ClearCache;
            AddressableAssetSettings.OnModificationGlobal += (settings, change, data) => ClearCache();
        }

        /// <summary>Every mode definition in the project, by mode id.</summary>
        public static IReadOnlyList<LevelModeDefinition> Modes()
        {
            _modes?.RemoveAll(mode => mode == null);
            return _modes ??= AssetDatabase.FindAssets("t:" + nameof(LevelModeDefinition))
                .Select(guid => AssetDatabase.LoadAssetAtPath<LevelModeDefinition>(AssetDatabase.GUIDToAssetPath(guid)))
                .Where(mode => mode != null)
                .OrderBy(mode => mode.ModeId, StringComparer.Ordinal)
                .ToList();
        }

        /// <summary>The Addressables address of a prefab, or null when it is not Addressable.</summary>
        public static string AddressOf(GameObject prefab)
        {
            AddressableAssetSettings settings = AddressableAssetSettingsDefaultObject.Settings;
            string guid = prefab != null ? AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(prefab)) : null;
            return settings != null && !string.IsNullOrEmpty(guid) ? settings.FindAssetEntry(guid)?.address : null;
        }

        /// <summary>The prefab behind an Addressables address, or null.</summary>
        public static GameObject PrefabAt(string address)
        {
            if (string.IsNullOrWhiteSpace(address))
            {
                return null;
            }

            if (_pathByAddress == null)
            {
                _pathByAddress = new Dictionary<string, string>(StringComparer.Ordinal);
                AddressableAssetSettings settings = AddressableAssetSettingsDefaultObject.Settings;
                foreach (AddressableAssetEntry entry in settings != null
                    ? settings.groups.Where(group => group != null).SelectMany(group => group.entries)
                    : Enumerable.Empty<AddressableAssetEntry>())
                {
                    _pathByAddress[entry.address] = entry.AssetPath;
                }
            }

            return _pathByAddress.TryGetValue(address, out string path)
                ? AssetDatabase.LoadAssetAtPath<GameObject>(path) : null;
        }

        private static void ClearCache()
        {
            _modes = null;
            _pathByAddress = null;
        }

        /// <summary>The modes whose catalog lists the address, with its 1-based level number in each.</summary>
        public static IReadOnlyList<(LevelModeDefinition Mode, int Number)> Placements(string address)
        {
            var found = new List<(LevelModeDefinition, int)>();
            if (string.IsNullOrEmpty(address))
            {
                return found;
            }

            foreach (LevelModeDefinition mode in Modes().Where(mode => mode.Levels != null))
            {
                for (int number = 1; number <= mode.Levels.Count; number++)
                {
                    if (mode.Levels.AddressOf(number) == address)
                    {
                        found.Add((mode, number));
                    }
                }
            }

            return found;
        }

        /// <summary>
        /// Makes every prefab directly in <paramref name="folder"/> Addressable under its file name (a prefab that
        /// already has an address keeps it), then names the catalog's levels by the format those addresses share.
        /// Returns a message for the user: the format and count it set, or why it could not.
        /// </summary>
        public static string AddLevelFolder(LevelCatalog catalog, string folder)
        {
            if (catalog == null || !AssetDatabase.IsValidFolder(folder))
            {
                return "Pick a folder inside the project.";
            }

            string[] paths = AssetDatabase.FindAssets("t:Prefab", new[] { folder })
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(path => string.Equals(Path.GetDirectoryName(path)?.Replace('\\', '/'), folder,
                    StringComparison.Ordinal))
                .ToArray();
            AddressableAssetSettings settings = AddressableAssetSettingsDefaultObject.GetSettings(true);
            AddressableAssetGroup group = GroupOfFirstLevel(settings, catalog) ?? settings.DefaultGroup;
            var addresses = new List<string>();
            foreach (string path in paths)
            {
                string guid = AssetDatabase.AssetPathToGUID(path);
                AddressableAssetEntry entry = settings.FindAssetEntry(guid);
                if (entry == null)
                {
                    entry = settings.CreateOrMoveEntry(guid, group, false, false);
                    entry.address = Path.GetFileNameWithoutExtension(path);
                }

                addresses.Add(entry.address);
            }

            settings.SetDirty(AddressableAssetSettings.ModificationEvent.BatchModification, null, true, true);
            ClearCache();
            if (!LevelAddressPattern.TryDetect(addresses, out string format, out int count))
            {
                return $"The {addresses.Count} prefab addresses in '{folder}' do not share one name with a level " +
                    "number (like Level1, Level2), so the catalog was not changed.";
            }

            var serialized = new SerializedObject(catalog);
            serialized.FindProperty("addressFormat").stringValue = format;
            serialized.FindProperty("levelCount").intValue = count;
            serialized.ApplyModifiedProperties();
            return $"Levels are now named '{format}', 1 to {count}.";
        }

        private static AddressableAssetGroup GroupOfFirstLevel(AddressableAssetSettings settings, LevelCatalog catalog)
        {
            GameObject first = catalog.Count > 0 ? PrefabAt(catalog.AddressAt(1)) : null;
            return first == null ? null
                : settings.FindAssetEntry(AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(first)))
                    ?.parentGroup;
        }

        /// <summary>
        /// Sets catalog entry <paramref name="index"/> (or appends when it equals the count) to the prefab, making
        /// the prefab Addressable next to the catalog's other levels when it is not yet.
        /// </summary>
        public static void SetLevel(LevelCatalog catalog, int index, GameObject prefab)
        {
            if (catalog == null || prefab == null || !PrefabUtility.IsPartOfPrefabAsset(prefab))
            {
                return;
            }

            // A catalog named by an address format has no list: the prefab only has to be Addressable under its file
            // name, and the level count grows to include it.
            if (catalog.UsesAddressFormat)
            {
                if (AddressOf(prefab) == null)
                {
                    MakeAddressable(catalog, prefab);
                }

                if (index + 1 > catalog.Count)
                {
                    var formatted = new SerializedObject(catalog);
                    formatted.FindProperty("levelCount").intValue = index + 1;
                    formatted.ApplyModifiedProperties();
                }

                return;
            }

            string address = AddressOf(prefab) ?? MakeAddressable(catalog, prefab);
            var serialized = new SerializedObject(catalog);
            SerializedProperty levels = serialized.FindProperty(LevelsProperty);
            if (index >= levels.arraySize)
            {
                index = levels.arraySize;
                levels.arraySize++;
            }

            levels.GetArrayElementAtIndex(index).stringValue = address;
            serialized.ApplyModifiedProperties();
        }

        public static void Open(GameObject prefab)
        {
            if (prefab != null)
            {
                AssetDatabase.OpenAsset(prefab);
            }
        }

        public static void Play(GameObject prefab)
        {
            string address = AddressOf(prefab);
            if (address == null)
            {
                Debug.LogError($"'{(prefab != null ? prefab.name : "null")}' is not Addressable; add it to a level " +
                    "catalog first.", prefab);
                return;
            }

            PlayThisLevelMenu.Play(address);
        }

        /// <summary>Whether the object holds level data that can be exported.</summary>
        public static bool HasLevelData(GameObject root) =>
            root != null && root.GetComponentInChildren<ILevelDataParticipant>(true) != null;

        public static void ExportJson(GameObject root)
        {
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

        /// <summary>
        /// Opens the prefab in Prefab Mode and applies a JSON file there without saving, so it can be inspected and
        /// then saved or discarded. Undo reverts it.
        /// </summary>
        public static void ImportJson(GameObject prefab)
        {
            string json = ReadJson("Import Level Data");
            if (json == null)
            {
                return;
            }

            PrefabStage stage = PrefabStageUtility.GetCurrentPrefabStage();
            if (stage == null || stage.assetPath != AssetDatabase.GetAssetPath(prefab))
            {
                AssetDatabase.OpenAsset(prefab);
                stage = PrefabStageUtility.GetCurrentPrefabStage();
            }

            if (stage != null)
            {
                _ = ApplyAsync(stage.prefabContentsRoot, json, "Import Level Data");
            }
        }

        private static async Task ApplyAsync(GameObject root, string json, string action)
        {
            try
            {
                Undo.RegisterFullObjectHierarchyUndo(root, action);
                LevelDataImportResult result = await LevelData.ImportAsync(root, json);
                foreach (Component component in root.GetComponentsInChildren<Component>(true).Where(c => c != null))
                {
                    EditorUtility.SetDirty(component);
                }

                if (root.scene.IsValid())
                {
                    EditorSceneManager.MarkSceneDirty(root.scene);
                }

                string summary = $"{action}: {result.Applied} entries into '{root.name}'. Unknown: " +
                    $"{Join(result.UnknownKeys)}. Not in file: {Join(result.NotInFile)}.";
                if (!result.Succeeded)
                {
                    Debug.LogError(summary + " Errors: " + string.Join("; ", result.Errors), root);
                    return;
                }

                Debug.Log(summary, root);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception, root);
            }
        }

        private static string ReadJson(string title)
        {
            string path = EditorUtility.OpenFilePanel(title, string.Empty, "json");
            return string.IsNullOrEmpty(path) ? null : File.ReadAllText(path);
        }

        // Puts the prefab in the group of the catalog's first level, addressed by its file name.
        private static string MakeAddressable(LevelCatalog catalog, GameObject prefab)
        {
            AddressableAssetSettings settings = AddressableAssetSettingsDefaultObject.GetSettings(true);
            string sibling = catalog.Count > 0 ? catalog.AddressAt(1) : null;
            GameObject siblingPrefab = PrefabAt(sibling);
            AddressableAssetEntry siblingEntry = siblingPrefab != null
                ? settings.FindAssetEntry(AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(siblingPrefab)))
                : null;
            AddressableAssetGroup group = siblingEntry?.parentGroup ?? settings.DefaultGroup;
            string folder = sibling != null && sibling.Contains("/") ? sibling.Substring(0, sibling.LastIndexOf('/'))
                : "levels";
            string guid = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(prefab));
            AddressableAssetEntry entry = settings.CreateOrMoveEntry(guid, group);
            entry.address = prefab.name;
            settings.SetDirty(AddressableAssetSettings.ModificationEvent.EntryMoved, entry, true);
            return entry.address;
        }

        private static string Join(List<string> keys) => keys.Count == 0 ? "none" : string.Join(", ", keys);
    }
}
