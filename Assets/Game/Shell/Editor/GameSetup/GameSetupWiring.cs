using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.Bootstrap;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Game.Editor
{
    /// <summary>
    /// Wires new copies into the game: its feature set lists the copied configs and takes over a copied example's
    /// installers, localization, input actions and popup catalogs; its Addressables manifest registers a copy in the
    /// group its source is in. Adds only: never removes or swaps what the game already lists.
    /// </summary>
    internal static class GameSetupWiring
    {
        internal static string FeatureSetPath(string game)
        {
            return $"Assets/Game/{game}/Resources/{GameFeatureSet.ResourcesFolder}/{game}FeatureSet.asset";
        }

        internal static string ManifestPath(string game)
        {
            return $"Assets/Game/{game}/Editor/{game}AddressablesManifest.asset";
        }

        /// <summary>The game's own feature set (layer Game), or null.</summary>
        internal static GameFeatureSet FindGameFeatureSet(string game)
        {
            return GameFeatureProjectBuildValidator.FindFeatureSetPaths()
                .Where(path => GameFeatureProjects.ProjectOf(path) == game)
                .Select(AssetDatabase.LoadAssetAtPath<GameFeatureSet>)
                .FirstOrDefault(set => set != null && set.Layer == GameFeatureLayer.Game);
        }

        /// <summary>Wires the copies of <paramref name="rows"/> and returns what it did and what it left to the game.</summary>
        internal static List<string> Wire(IReadOnlyList<GameSetupRow> rows, string game, GameSetupRecord record)
        {
            var report = new List<string>();
            if (rows.Count == 0 || record == null)
            {
                return report;
            }

            GameFeatureSet featureSet = FindGameFeatureSet(game) ?? CreateFeatureSet(game, report);
            using (var serialized = new SerializedObject(featureSet))
            {
                foreach (GameSetupRow row in rows.Where(row => row.Source.IsConfigRoot))
                {
                    AddConfig(serialized, CopyOf(row.Source.Path, record) as ScriptableObject, report);
                }

                foreach (string root in rows.Where(row => row.Source.Kind == GameSetupKind.Example)
                             .Select(row => row.Source.Root).Distinct())
                {
                    MergeExample(serialized, root, record, report);
                }

                serialized.ApplyModifiedPropertiesWithoutUndo();
            }

            AssetDatabase.SaveAssetIfDirty(featureSet);
            RegisterAddressables(rows, game, record, report);
            return report;
        }

        private static GameFeatureSet CreateFeatureSet(string game, List<string> report)
        {
            string path = FeatureSetPath(game);
            Directory.CreateDirectory(Path.GetDirectoryName(path) ?? path);
            AssetDatabase.Refresh();
            var featureSet = ScriptableObject.CreateInstance<GameFeatureSet>();
            AssetDatabase.CreateAsset(featureSet, path);
            using (var serialized = new SerializedObject(featureSet))
            {
                serialized.FindProperty("layer").intValue = (int)GameFeatureLayer.Game;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }

            report.Add("Created " + path);
            return featureSet;
        }

        private static Object CopyOf(string sourcePath, GameSetupRecord record)
        {
            GameSetupRecord.Entry entry = record.Find(AssetDatabase.AssetPathToGUID(sourcePath));
            return entry == null ? null : AssetDatabase.LoadMainAssetAtPath(AssetDatabase.GUIDToAssetPath(entry.CopyGuid));
        }

        private static Object CopyOrSource(Object source, GameSetupRecord record)
        {
            return source == null ? null : CopyOf(AssetDatabase.GetAssetPath(source), record) ?? source;
        }

        private static void AddConfig(SerializedObject featureSet, ScriptableObject config, List<string> report)
        {
            if (config == null)
            {
                return;
            }

            SerializedProperty configs = featureSet.FindProperty("configs");
            Type type = config.GetType();
            for (int index = 0; index < configs.arraySize; index++)
            {
                Object listed = configs.GetArrayElementAtIndex(index).objectReferenceValue;
                if (listed == config)
                {
                    return;
                }

                if (listed != null && (listed.GetType().IsAssignableFrom(type) || type.IsAssignableFrom(listed.GetType())))
                {
                    report.Add($"Configs already lists {listed.name}; {config.name} was not added in its place.");
                    return;
                }
            }

            Append(configs, config);
            report.Add("Configs + " + config.name);
        }

        private static void MergeExample(SerializedObject featureSet, string root, GameSetupRecord record,
            List<string> report)
        {
            GameFeatureSet example = GameFeatureProjectBuildValidator.FindFeatureSetPaths()
                .Where(path => path.StartsWith(root, StringComparison.Ordinal))
                .Select(AssetDatabase.LoadAssetAtPath<GameFeatureSet>)
                .FirstOrDefault(set => set != null && set.Layer == GameFeatureLayer.Example);
            if (example == null)
            {
                return;
            }

            SerializedProperty installers = featureSet.FindProperty("installers");
            Object exampleInstallers = CopyOrSource(example.Installers, record);
            if (installers.objectReferenceValue == null)
            {
                installers.objectReferenceValue = exampleInstallers;
                report.Add("Installers = " + (exampleInstallers != null ? exampleInstallers.name : "none"));
            }
            else if (exampleInstallers != null && installers.objectReferenceValue != exampleInstallers)
            {
                report.Add($"Installers kept {installers.objectReferenceValue.name}; add the parts of " +
                           $"{exampleInstallers.name} the game needs to it.");
            }

            using (var source = new SerializedObject(example))
            {
                AppendMissing(featureSet.FindProperty("localization"),
                    Items(source.FindProperty("localization")).Select(item => CopyOrSource(item, record)));
                AppendMissing(featureSet.FindProperty("inputActions"),
                    Items(source.FindProperty("inputActions")).Select(item => CopyOrSource(item, record)));
                SerializedProperty scenes = source.FindProperty("popupCatalogs");
                for (int index = 0; index < scenes.arraySize; index++)
                {
                    SerializedProperty scene = scenes.GetArrayElementAtIndex(index);
                    MergePopups(featureSet.FindProperty("popupCatalogs"),
                        scene.FindPropertyRelative("scene").objectReferenceValue,
                        Items(scene.FindPropertyRelative("catalogs")), record);
                }
            }
        }

        private static List<Object> Items(SerializedProperty array)
        {
            var items = new List<Object>();
            for (int index = 0; array != null && index < array.arraySize; index++)
            {
                items.Add(array.GetArrayElementAtIndex(index).objectReferenceValue);
            }

            return items;
        }

        private static void MergePopups(SerializedProperty popupCatalogs, Object sceneAsset, List<Object> catalogs,
            GameSetupRecord record)
        {
            SerializedProperty element = null;
            for (int index = 0; index < popupCatalogs.arraySize && element == null; index++)
            {
                SerializedProperty candidate = popupCatalogs.GetArrayElementAtIndex(index);
                if (candidate.FindPropertyRelative("scene").objectReferenceValue == sceneAsset)
                {
                    element = candidate;
                }
            }

            if (element == null)
            {
                popupCatalogs.InsertArrayElementAtIndex(popupCatalogs.arraySize);
                element = popupCatalogs.GetArrayElementAtIndex(popupCatalogs.arraySize - 1);
                element.FindPropertyRelative("scene").objectReferenceValue = sceneAsset;
                element.FindPropertyRelative("catalogs").arraySize = 0;
            }

            AppendMissing(element.FindPropertyRelative("catalogs"), catalogs.Select(item =>
                CopyOrSource(item, record)));
        }

        private static void AppendMissing(SerializedProperty array, IEnumerable<Object> items)
        {
            foreach (Object item in items.Where(item => item != null))
            {
                bool listed = false;
                for (int index = 0; index < array.arraySize && !listed; index++)
                {
                    listed = array.GetArrayElementAtIndex(index).objectReferenceValue == item;
                }

                if (!listed)
                {
                    Append(array, item);
                }
            }
        }

        private static void Append(SerializedProperty array, Object item)
        {
            array.InsertArrayElementAtIndex(array.arraySize);
            array.GetArrayElementAtIndex(array.arraySize - 1).objectReferenceValue = item;
        }

        private static void RegisterAddressables(IReadOnlyList<GameSetupRow> rows, string game,
            GameSetupRecord record, List<string> report)
        {
            var wanted = new List<(Object Copy, string Group)>();
            IReadOnlyList<AddressablesManifest> manifests = AddressablesSync.FindManifests();
            foreach (GameSetupRow row in rows)
            {
                string group = manifests.SelectMany(manifest => manifest.Entries)
                    .Where(entry => entry.Asset != null && AssetDatabase.GetAssetPath(entry.Asset) == row.Source.Path)
                    .Select(entry => entry.Group).FirstOrDefault();
                Object copy = group == null ? null : CopyOf(row.Source.Path, record);
                if (copy != null)
                {
                    wanted.Add((copy, group));
                }
            }

            if (wanted.Count == 0)
            {
                return;
            }

            AddressablesManifest manifest = LoadOrCreateManifest(game);
            List<AddressablesManifest.Entry> entries = manifest.Entries.ToList();
            entries.AddRange(wanted.Where(item => entries.All(entry => entry.Asset != item.Copy))
                .Select(item => new AddressablesManifest.Entry(item.Copy, item.Group)));
            manifest.Replace(entries);
            EditorUtility.SetDirty(manifest);
            AssetDatabase.SaveAssetIfDirty(manifest);
            report.Add($"Addressables manifest lists {wanted.Count} copies");
            try
            {
                AddressablesSync.Sync();
            }
            catch (Exception exception)
            {
                report.Add("Addressables sync failed: " + exception.Message + ". Run Sync from the Addressables menu.");
            }
        }

        private static AddressablesManifest LoadOrCreateManifest(string game)
        {
            string path = ManifestPath(game);
            AddressablesManifest manifest = AddressablesSync.FindManifests().FirstOrDefault(found =>
                !found.Examples && GameFeatureProjects.ProjectOf(AssetDatabase.GetAssetPath(found)) == game);
            if (manifest != null)
            {
                return manifest;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(path) ?? path);
            AssetDatabase.Refresh();
            manifest = ScriptableObject.CreateInstance<AddressablesManifest>();
            AssetDatabase.CreateAsset(manifest, path);
            return manifest;
        }
    }
}
