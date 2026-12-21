using System;
using System.Collections.Generic;
using System.Linq;
using Game.Bootstrap;
using UnityEditor;
using UnityEditor.AddressableAssets.Settings;

namespace Game.Editor
{
    /// <summary>
    /// Keeps the feature sets a build loads at startup in Addressables under <see cref="GameFeatureSet.Label"/>. One
    /// already in a group stays there; a new one goes to <see cref="FeatureSetsGroup"/>.
    /// </summary>
    public static partial class AddressablesSync
    {
        /// <summary>Where a feature set no group holds yet is registered.</summary>
        public const string FeatureSetsGroup = "GameFeatures";

        /// <summary>
        /// The feature sets a build loads from Addressables: not those in Resources, and not an example the build
        /// leaves out, because the game has its own feature set or the example comes from a package.
        /// </summary>
        internal static IReadOnlyList<string> SelectFeatureSets(
            IReadOnlyList<string> paths, Func<string, GameFeatureLayer?> layerOf)
        {
            bool hasGame = paths.Any(path => layerOf(path) == GameFeatureLayer.Game);
            return paths.Where(path => !GameFeatureProjects.IsInResources(path) &&
                    (layerOf(path) != GameFeatureLayer.Example ||
                     !hasGame && !path.StartsWith("Packages/", StringComparison.Ordinal)))
                .OrderBy(path => path, StringComparer.Ordinal)
                .ToList();
        }

        private static IReadOnlyList<string> FindShippedFeatureSets()
        {
            return SelectFeatureSets(GameFeatureProjectBuildValidator.FindFeatureSetPaths(),
                path => AssetDatabase.LoadAssetAtPath<GameFeatureSet>(path)?.Layer);
        }

        private static void SyncFeatureSets(AddressableAssetSettings settings, List<string> changes)
        {
            IReadOnlyList<string> shipped = FindShippedFeatureSets();
            foreach (string path in shipped)
            {
                string guid = AssetDatabase.AssetPathToGUID(path);
                AddressableAssetEntry entry = settings.FindAssetEntry(guid);
                if (entry == null)
                {
                    AddressableAssetGroup group = settings.FindGroup(FeatureSetsGroup) ??
                        CreateGroup(settings, FeatureSetsGroup);
                    entry = settings.CreateOrMoveEntry(guid, group, false, false);
                    entry.SetAddress(System.IO.Path.GetFileNameWithoutExtension(path), false);
                    changes.Add($"{path} -> {FeatureSetsGroup}");
                }

                if (!entry.labels.Contains(GameFeatureSet.Label))
                {
                    entry.SetLabel(GameFeatureSet.Label, true, true, false);
                    changes.Add($"{path} label {GameFeatureSet.Label}");
                }
            }

            foreach (AddressableAssetEntry entry in FindLabelled(settings, shipped))
            {
                entry.SetLabel(GameFeatureSet.Label, false, false, false);
                changes.Add($"{entry.AssetPath} label {GameFeatureSet.Label} removed");
            }
        }

        private static IEnumerable<string> FindFeatureSetDrift(AddressableAssetSettings settings)
        {
            IReadOnlyList<string> shipped = FindShippedFeatureSets();
            foreach (string path in shipped)
            {
                AddressableAssetEntry entry = settings.FindAssetEntry(AssetDatabase.AssetPathToGUID(path));
                if (entry == null || !entry.labels.Contains(GameFeatureSet.Label))
                {
                    yield return $"{path} is not in Addressables with label {GameFeatureSet.Label}";
                }
                else if (!IsInBuild(entry.parentGroup))
                {
                    yield return $"{path} is in group {entry.parentGroup.Name}, which the build leaves out";
                }
            }

            foreach (AddressableAssetEntry entry in FindLabelled(settings, shipped))
            {
                yield return $"{entry.AssetPath} has label {GameFeatureSet.Label} but the build does not use it";
            }
        }

        private static bool IsInBuild(AddressableAssetGroup group)
        {
            var schema = group.GetSchema<UnityEditor.AddressableAssets.Settings.GroupSchemas.BundledAssetGroupSchema>();
            return schema != null && schema.IncludeInBuild;
        }

        private static List<AddressableAssetEntry> FindLabelled(
            AddressableAssetSettings settings, IReadOnlyList<string> shipped)
        {
            return settings.groups.Where(group => group != null).SelectMany(group => group.entries)
                .Where(entry => entry.labels.Contains(GameFeatureSet.Label) && !shipped.Contains(entry.AssetPath))
                .ToList();
        }
    }
}
