using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using Game.Bootstrap;
using UnityArchitect.Platforms.Unity.Localization;
using UnityEngine;

namespace Game.Editor
{
    /// <summary>
    /// Makes the project's Addressables match every <see cref="AddressablesManifest"/> in Assets and Packages: it
    /// creates missing groups, registers each asset under its file name and removes, from the groups the manifests
    /// name, entries no manifest lists. Groups no manifest names are left alone. A template's examples manifest counts
    /// only in the template's own repository (see <see cref="AddressablesManifest.Examples"/>). Feature sets need no
    /// manifest: it registers them itself.
    /// </summary>
    public static partial class AddressablesSync
    {
        /// <summary>The shell's font profile and fonts; left out of the build when a game supplies its own profile.</summary>
        public const string ShellFontsGroup = "ShellFonts";

        /// <summary>The shell's Splash scene; left out of the build when a game replaces the Splash scene.</summary>
        public const string ShellSplashGroup = "ShellSplash";

        internal readonly struct Wanted
        {
            public Wanted(string guid, string path, string address, string group)
            {
                Guid = guid;
                Path = path;
                Address = address;
                Group = group;
            }

            public string Guid { get; }
            public string Path { get; }
            public string Address { get; }
            public string Group { get; }
        }

        [MenuItem("Tools/Unity Architect/Sync Addressables")]
        public static void SyncFromMenu()
        {
            IReadOnlyList<string> changes = Sync();
            Debug.Log(changes.Count == 0
                ? "Addressables already match the manifests."
                : "Addressables synced:\n" + string.Join("\n", changes));
        }

        /// <summary>Applies the manifests; returns what changed.</summary>
        public static IReadOnlyList<string> Sync()
        {
            var changes = new List<string>();
            AddressableAssetSettings settings = AddressableAssetSettingsDefaultObject.Settings;
            if (settings == null)
            {
                // A new project installing the shell has none yet; create Unity's default settings.
                settings = AddressableAssetSettingsDefaultObject.GetSettings(true);
                changes.Add("Addressables settings created");
            }

            IReadOnlyList<Wanted> all = Collect(FindManifests());
            IReadOnlyCollection<string> skipped = FindReplacedGroups();
            IReadOnlyList<Wanted> wanted = all.Where(value => !skipped.Contains(value.Group)).ToList();
            foreach (string group in wanted.Select(value => value.Group).Distinct())
            {
                if (settings.FindGroup(group) == null)
                {
                    CreateGroup(settings, group);
                    changes.Add($"group {group} created");
                }
            }

            foreach (Wanted value in wanted)
            {
                AddressableAssetGroup group = settings.FindGroup(value.Group);
                AddressableAssetEntry entry = settings.FindAssetEntry(value.Guid);
                if (entry == null || entry.parentGroup != group)
                {
                    entry = settings.CreateOrMoveEntry(value.Guid, group, false, false);
                    changes.Add($"{value.Path} -> {value.Group}");
                }

                if (entry.address != value.Address)
                {
                    entry.SetAddress(value.Address, false);
                    changes.Add($"{value.Path} address {value.Address}");
                }
            }

            foreach (string stale in FindStale(settings, all, wanted))
            {
                settings.RemoveAssetEntry(stale, false);
                changes.Add($"{AssetDatabase.GUIDToAssetPath(stale)} removed");
            }

            SyncFeatureSets(settings, changes);
            if (changes.Count > 0)
            {
                settings.SetDirty(AddressableAssetSettings.ModificationEvent.BatchModification, null, true, true);
                AssetDatabase.SaveAssets();
            }

            return changes;
        }

        /// <summary>What Sync would change, so a test or a build can fail when someone forgot to run it.</summary>
        public static IReadOnlyList<string> FindDrift()
        {
            AddressableAssetSettings settings = RequireSettings();
            IReadOnlyList<Wanted> all = Collect(FindManifests());
            IReadOnlyCollection<string> skipped = FindReplacedGroups();
            IReadOnlyList<Wanted> wanted = all.Where(value => !skipped.Contains(value.Group)).ToList();
            var drift = new List<string>();
            foreach (Wanted value in wanted)
            {
                AddressableAssetEntry entry = settings.FindAssetEntry(value.Guid);
                if (entry == null || entry.parentGroup == null || entry.parentGroup.Name != value.Group)
                {
                    drift.Add($"{value.Path} is not in group {value.Group}");
                }
                else if (entry.address != value.Address)
                {
                    drift.Add($"{value.Path} has address {entry.address}, not {value.Address}");
                }
            }

            drift.AddRange(FindStale(settings, all, wanted)
                .Select(guid => $"{AssetDatabase.GUIDToAssetPath(guid)} is listed by no manifest"));
            drift.AddRange(FindFeatureSetDrift(settings));
            return drift;
        }

        internal static IReadOnlyList<AddressablesManifest> FindManifests()
        {
            return AssetDatabase.FindAssets("t:" + nameof(AddressablesManifest))
                .Select(AssetDatabase.GUIDToAssetPath)
                .OrderBy(path => path, StringComparer.Ordinal)
                .Select(path => (path, manifest: AssetDatabase.LoadAssetAtPath<AddressablesManifest>(path)))
                .Where(found => Registers(found.path, found.manifest))
                .Select(found => found.manifest)
                .ToList();
        }

        /// <summary>
        /// False for a missing manifest and for a template's examples installed from a package: a game copies the
        /// examples it wants, so the package's own copies stay out of its build.
        /// </summary>
        internal static bool Registers(string path, AddressablesManifest manifest)
        {
            return manifest != null &&
                !(manifest.Examples && path.StartsWith("Packages/", StringComparison.Ordinal));
        }

        /// <summary>
        /// The entries the manifests ask for; throws on an empty entry or a repeated address. A package's manifest
        /// lists the content of its sample: an entry whose asset the game deleted after moving the sample in is
        /// skipped (see <see cref="SkipsMissingAssets"/>).
        /// </summary>
        internal static IReadOnlyList<Wanted> Collect(IReadOnlyList<AddressablesManifest> manifests)
        {
            var byGuid = new Dictionary<string, Wanted>(StringComparer.Ordinal);
            var byAddress = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (AddressablesManifest manifest in manifests)
            {
                bool skipMissing = SkipsMissingAssets(AssetDatabase.GetAssetPath(manifest));
                for (int index = 0; index < manifest.Entries.Count; index++)
                {
                    AddressablesManifest.Entry entry = manifest.Entries[index];
                    string path = entry?.Asset == null ? null : AssetDatabase.GetAssetPath(entry.Asset);
                    if (string.IsNullOrEmpty(path) && skipMissing && entry != null)
                    {
                        continue;
                    }

                    if (string.IsNullOrEmpty(path) || string.IsNullOrWhiteSpace(entry.Group))
                    {
                        throw new InvalidOperationException(
                            $"Addressables manifest '{manifest.name}' has an entry without an asset or a group at " +
                            $"index {index}.");
                    }

                    string guid = AssetDatabase.AssetPathToGUID(path);
                    var wanted = new Wanted(guid, path, Path.GetFileNameWithoutExtension(path), entry.Group.Trim());
                    if (byGuid.TryGetValue(guid, out Wanted listed))
                    {
                        if (listed.Group != wanted.Group)
                        {
                            throw new InvalidOperationException(
                                $"'{path}' is listed in groups {listed.Group} and {wanted.Group}; keep one.");
                        }

                        continue;
                    }

                    if (byAddress.TryGetValue(wanted.Address, out string other))
                    {
                        throw new InvalidOperationException(
                            $"Addressables address '{wanted.Address}' is used by '{other}' and '{path}'. Addresses " +
                            "are file names, so rename one of them.");
                    }

                    byGuid.Add(guid, wanted);
                    byAddress.Add(wanted.Address, path);
                }
            }

            return byGuid.Values.ToList();
        }

        /// <summary>
        /// True for a manifest installed with a package: it names assets of the package's sample, which a game moves
        /// into its own folder and may delete. A manifest the project authors must name every asset.
        /// </summary>
        internal static bool SkipsMissingAssets(string manifestPath) =>
            !string.IsNullOrEmpty(manifestPath) && manifestPath.StartsWith("Packages/", StringComparison.Ordinal);

        /// <summary>
        /// The shell groups a game's feature set makes unused: its own font profile replaces ShellFonts, its own
        /// Splash scene replaces ShellSplash. Their entries are removed so the build leaves them out.
        /// </summary>
        internal static IReadOnlyCollection<string> FindReplacedGroups()
        {
            var replaced = new HashSet<string>(StringComparer.Ordinal);
            foreach (string path in GameFeatureProjectBuildValidator.FindFeatureSetPaths())
            {
                GameFeatureSet featureSet = AssetDatabase.LoadAssetAtPath<GameFeatureSet>(path);
                if (featureSet == null)
                {
                    continue;
                }

                if (featureSet.Configs.Any(config => config is LocalizedFontProfile))
                {
                    replaced.Add(ShellFontsGroup);
                }

                if (featureSet.SplashScene != null)
                {
                    replaced.Add(ShellSplashGroup);
                }
            }

            return replaced;
        }

        private static IEnumerable<string> FindStale(
            AddressableAssetSettings settings, IReadOnlyList<Wanted> all, IReadOnlyList<Wanted> wanted)
        {
            var managed = new HashSet<string>(all.Select(value => value.Group), StringComparer.Ordinal);
            var listed = new HashSet<string>(wanted.Select(value => value.Guid), StringComparer.Ordinal);
            listed.UnionWith(FindShippedFeatureSets().Select(AssetDatabase.AssetPathToGUID));
            return settings.groups
                .Where(group => group != null && managed.Contains(group.Name))
                .SelectMany(group => group.entries)
                .Select(entry => entry.guid)
                .Where(guid => !listed.Contains(guid))
                .ToList();
        }

        private static AddressableAssetGroup CreateGroup(AddressableAssetSettings settings, string name)
        {
            return settings.CreateGroup(name, false, false, false, settings.DefaultGroup.Schemas,
                settings.DefaultGroup.SchemaTypes.ToArray());
        }

        private static AddressableAssetSettings RequireSettings()
        {
            return AddressableAssetSettingsDefaultObject.Settings
                ?? throw new InvalidOperationException("The project has no Addressables settings.");
        }
    }
}
