using System;
using System.Collections.Generic;
using System.Linq;
using Game.Bootstrap;
using UnityEditor;
using UnityEngine;

namespace Game.Editor
{
    /// <summary>
    /// Finds what Game Setup can copy: every asset of a template's examples (feature sets of layer Example), the
    /// configs a template's feature set uses (its Configs and the configs its installers hold), and the shell's
    /// settings configs, and the sample configs in the Configs folder of each Unity Architect package. Each source
    /// lists the other sources it references, by GUID or by a bare GUID string.
    /// </summary>
    internal static class GameSetupSources
    {
        private static readonly string[] ShellConfigTypes =
            { "GameRuntimeConfig", "SplashConfig", "LoadingConfig", "TransitionConfig" };

        private const string PackagePrefix = "Packages/com.unityarchitect.";
        private const string SourcePrefix = "Assets/UnityArchitect/";

        private static readonly HashSet<string> NeverCopied = new HashSet<string>(StringComparer.Ordinal)
        {
            "GameFeatureSet", "MonoScript", "SceneAsset", "DefaultAsset", "AssemblyDefinitionAsset",
            "AssemblyDefinitionReferenceAsset", "AddressablesManifest", "GameSetupRecord",
        };

        private static readonly HashSet<string> TemplateOwned = new HashSet<string>(StringComparer.Ordinal)
        {
            "GameScene", "ApplicationRoute", "LocalizationConfig", "InputActionAsset", "UINavigationCatalog",
        };

        internal static List<GameSetupSource> Find(IEnumerable<string> featureSetPaths, string game)
        {
            var sources = new Dictionary<string, GameSetupSource>(StringComparer.Ordinal);
            List<string> paths = featureSetPaths.Where(path => GameFeatureProjects.ProjectOf(path) != game).ToList();
            List<string> exampleRoots = paths.Where(path => LayerOf(path) == GameFeatureLayer.Example)
                .Select(RootOf).ToList();
            foreach (string path in paths)
            {
                GameFeatureLayer? layer = LayerOf(path);
                if (layer == GameFeatureLayer.Example)
                {
                    AddExample(sources, path);
                }
                else if (layer == GameFeatureLayer.Template)
                {
                    AddTemplate(sources, path, exampleRoots);
                }
            }

            AddShell(sources, game);
            AddPackages(sources);
            LinkDependencies(sources);
            return sources.Values.OrderBy(source => source.Kind).ThenBy(source => source.Label, StringComparer.Ordinal)
                .ThenBy(source => source.Path, StringComparer.Ordinal).ToList();
        }

        /// <summary>The folder a feature set's content sits in: the parent of its Resources folder, ending in '/'.</summary>
        internal static string RootOf(string featureSetPath)
        {
            int index = featureSetPath.IndexOf("/Resources/" + GameFeatureSet.ResourcesFolder + "/",
                StringComparison.Ordinal);
            return index < 0 ? featureSetPath.Substring(0, featureSetPath.LastIndexOf('/') + 1)
                : featureSetPath.Substring(0, index + 1);
        }

        private static GameFeatureLayer? LayerOf(string path)
        {
            return AssetDatabase.LoadAssetAtPath<GameFeatureSet>(path)?.Layer;
        }

        private static void AddExample(Dictionary<string, GameSetupSource> sources, string featureSetPath)
        {
            string root = RootOf(featureSetPath);
            string name = root.TrimEnd('/').Substring(root.TrimEnd('/').LastIndexOf('/') + 1);
            int examples = root.IndexOf("/Examples/", StringComparison.Ordinal);
            string area = examples < 0 ? "Gameplay" : LastSegment(root.Substring(0, examples));
            var configs = new HashSet<string>(ReferencesIn(featureSetPath, "configs"), StringComparer.Ordinal);
            foreach (string path in Closure(new[] { featureSetPath }, candidate =>
                         candidate.StartsWith(root, StringComparison.Ordinal) && !candidate.Contains("/Tests/") &&
                         IsCopyable(candidate)))
            {
                string guid = AssetDatabase.AssetPathToGUID(path);
                Add(sources, new GameSetupSource(guid, path, GameSetupKind.Example, "Example: " + name, root, area,
                    name, true) { IsConfigRoot = configs.Contains(guid) });
            }
        }

        private static void AddTemplate(Dictionary<string, GameSetupSource> sources, string featureSetPath,
            IReadOnlyList<string> exampleRoots)
        {
            string root = RootOf(featureSetPath);
            string label = "Template: " + LastSegment(root.TrimEnd('/'));
            Func<string, bool> inTemplate = candidate => candidate.StartsWith(root, StringComparison.Ordinal) &&
                !exampleRoots.Any(example => candidate.StartsWith(example, StringComparison.Ordinal)) &&
                IsCopyable(candidate) && !TemplateOwned.Contains(TypeNameOf(candidate));
            var held = new HashSet<string>(StringComparer.Ordinal);
            string installers = AssetDatabase.GUIDToAssetPath(ReferencesIn(featureSetPath, "installers").FirstOrDefault());
            if (!string.IsNullOrEmpty(installers))
            {
                held.UnionWith(AssetDatabase.GetDependencies(installers, false)
                    .Where(path => path.EndsWith(".asset", StringComparison.Ordinal) && inTemplate(path)));
            }

            var listed = new HashSet<string>(ReferencesIn(featureSetPath, "configs")
                .Select(AssetDatabase.GUIDToAssetPath).Where(inTemplate), StringComparer.Ordinal);
            foreach (string path in Closure(held.Concat(listed), inTemplate))
            {
                bool seed = held.Contains(path) || listed.Contains(path);
                Add(sources, new GameSetupSource(AssetDatabase.AssetPathToGUID(path), path, GameSetupKind.Template,
                    label, root, LastSegment(root.TrimEnd('/')), null, held.Contains(path)) { IsConfigRoot = seed });
            }
        }

        private static void AddShell(Dictionary<string, GameSetupSource> sources, string game)
        {
            string shellRoot = FindShellRoot(game);
            if (shellRoot == null)
            {
                return;
            }

            var seeds = new HashSet<string>(StringComparer.Ordinal);
            string services = shellRoot + "Persistent/Configs/Services";
            if (AssetDatabase.IsValidFolder(services))
            {
                seeds.UnionWith(AssetDatabase.FindAssets("t:ScriptableObject", new[] { services })
                    .Select(AssetDatabase.GUIDToAssetPath));
            }

            foreach (string type in ShellConfigTypes)
            {
                seeds.UnionWith(AssetDatabase.FindAssets("t:" + type).Select(AssetDatabase.GUIDToAssetPath)
                    .Where(path => path.StartsWith(shellRoot, StringComparison.Ordinal)));
            }

            Func<string, bool> inShell = candidate => candidate.StartsWith(shellRoot, StringComparison.Ordinal) &&
                candidate.Contains("/Configs/") && IsCopyable(candidate) &&
                !TemplateOwned.Contains(TypeNameOf(candidate));
            foreach (string path in Closure(seeds.Where(inShell), inShell))
            {
                int configs = path.IndexOf("/Configs/", shellRoot.Length - 1, StringComparison.Ordinal);
                string scene = path.Substring(shellRoot.Length, configs - shellRoot.Length);
                string target = scene == "Persistent" || scene == "Shared" ? "Shared/Configs" : scene + "/Configs";
                Add(sources, new GameSetupSource(AssetDatabase.AssetPathToGUID(path), path, GameSetupKind.Shell,
                    "Shell", path.Substring(0, configs + "/Configs/".Length), target, null, false)
                    { IsConfigRoot = seeds.Contains(path) });
            }
        }

        /// <summary>
        /// The sample configs a Unity Architect package keeps in its Configs folder, in the source repository
        /// under Assets/UnityArchitect. The game lists them itself, such as in a composite provider.
        /// </summary>
        private static void AddPackages(Dictionary<string, GameSetupSource> sources)
        {
            foreach (string path in AssetDatabase.FindAssets("t:ScriptableObject").Select(AssetDatabase.GUIDToAssetPath)
                         .Where(IsPackageSample).Where(IsCopyable).Distinct())
            {
                int configs = path.IndexOf("/Configs/", StringComparison.Ordinal);
                string module = ModuleOf(path.Substring(0, configs));
                Add(sources, new GameSetupSource(AssetDatabase.AssetPathToGUID(path), path, GameSetupKind.Package,
                    "Package: " + module, path.Substring(0, configs + "/Configs/".Length),
                    "Shared/Configs/Services/" + module, null, false));
            }
        }

        internal static bool IsPackageSample(string path)
        {
            return (path.StartsWith(PackagePrefix, StringComparison.Ordinal) ||
                    path.StartsWith(SourcePrefix, StringComparison.Ordinal)) &&
                path.Contains("/Configs/") && !path.Contains("/Tests/");
        }

        /// <summary>
        /// The folder that holds Configs, such as "Packages/com.unityarchitect.adjust/Adjust" or
        /// "Assets/UnityArchitect/Providers/Adjust", gives "Adjust"; a package's own root gives its name's first word.
        /// </summary>
        internal static string ModuleOf(string folder)
        {
            string name = LastSegment(folder);
            if (folder.LastIndexOf('/') != "Packages".Length || !folder.StartsWith(PackagePrefix, StringComparison.Ordinal))
            {
                return name;
            }

            string module = name.Substring(PackagePrefix.Length - "Packages/".Length).Split('-')[0];
            return module.Length == 0 ? name : char.ToUpperInvariant(module[0]) + module.Substring(1);
        }

        private static string FindShellRoot(string game)
        {
            foreach (string guid in AssetDatabase.FindAssets("t:GameRuntimeConfig"))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                int shell = path.IndexOf("/Shell/", StringComparison.Ordinal);
                if (shell >= 0 && GameFeatureProjects.ProjectOf(path) != game)
                {
                    return path.Substring(0, shell + "/Shell/".Length);
                }
            }

            return null;
        }

        /// <summary>
        /// A source listed by another source of its group stays out of the feature set's Configs: the copy of the
        /// config that holds it brings it along.
        /// </summary>
        private static void LinkDependencies(Dictionary<string, GameSetupSource> sources)
        {
            foreach (GameSetupSource source in sources.Values)
            {
                IEnumerable<string> guids = AssetDatabase.GetDependencies(source.Path, false)
                    .Select(AssetDatabase.AssetPathToGUID).Concat(GameSetupFiles.GuidsIn(source.Path));
                foreach (string guid in guids.Distinct())
                {
                    if (guid != source.Guid && sources.ContainsKey(guid))
                    {
                        source.Dependencies.Add(guid);
                    }
                }
            }

            foreach (GameSetupSource source in sources.Values.Where(source => source.Kind != GameSetupKind.Example))
            {
                foreach (string guid in source.Dependencies)
                {
                    GameSetupSource held = sources[guid];
                    if (held.Kind == source.Kind && source.IsConfigRoot)
                    {
                        held.IsConfigRoot = false;
                    }
                }
            }
        }

        /// <summary>The seeds and every asset they reach, by GUID or bare GUID string, that <paramref name="keep"/> keeps.</summary>
        private static IEnumerable<string> Closure(IEnumerable<string> seeds, Func<string, bool> keep)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var pending = new Queue<string>(seeds);
            while (pending.Count > 0)
            {
                string path = pending.Dequeue();
                if (!seen.Add(path))
                {
                    continue;
                }

                IEnumerable<string> next = AssetDatabase.GetDependencies(path, false)
                    .Concat(GameSetupFiles.GuidsIn(path).Select(AssetDatabase.GUIDToAssetPath));
                foreach (string candidate in next.Where(candidate => !seen.Contains(candidate) && keep(candidate)))
                {
                    pending.Enqueue(candidate);
                }
            }

            return seen.Where(keep);
        }

        private static IEnumerable<string> ReferencesIn(string featureSetPath, string property)
        {
            var featureSet = AssetDatabase.LoadAssetAtPath<GameFeatureSet>(featureSetPath);
            using (var serialized = new SerializedObject(featureSet))
            {
                SerializedProperty field = serialized.FindProperty(property);
                if (field == null)
                {
                    yield break;
                }

                if (!field.isArray)
                {
                    yield return GuidOf(field.objectReferenceValue);
                    yield break;
                }

                for (int index = 0; index < field.arraySize; index++)
                {
                    yield return GuidOf(field.GetArrayElementAtIndex(index).objectReferenceValue);
                }
            }
        }

        private static string GuidOf(UnityEngine.Object asset)
        {
            return asset == null ? null : AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(asset));
        }

        private static bool IsCopyable(string path)
        {
            return !string.IsNullOrEmpty(path) && path.Contains(".") && !NeverCopied.Contains(TypeNameOf(path));
        }

        private static string TypeNameOf(string path)
        {
            return AssetDatabase.GetMainAssetTypeAtPath(path)?.Name ?? string.Empty;
        }

        private static string LastSegment(string path)
        {
            return path.Substring(path.LastIndexOf('/') + 1);
        }

        private static void Add(Dictionary<string, GameSetupSource> sources, GameSetupSource source)
        {
            if (!string.IsNullOrEmpty(source.Guid) && !sources.ContainsKey(source.Guid))
            {
                sources.Add(source.Guid, source);
            }
        }
    }
}
