using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;

namespace UnityAIWorkspace.Editor
{
    [Serializable]
    internal sealed class AssetReference
    {
        public string path;
        public string kind;
        public List<string> scriptDependencies = new List<string>();
        public List<string> linkedPrefabs = new List<string>();
    }

    [Serializable]
    internal sealed class UnityAssetIndex
    {
        public string root;
        public string generatedUtc;
        public int totalScenes;
        public int totalPrefabs;
        public int totalScriptableObjects;
        public List<AssetReference> samples = new List<AssetReference>();
    }

    internal static class UnityAssetDiscovery
    {
        public static UnityAssetIndex Scan(string root)
        {
            var folders = new[] { root };
            var scenes = FindPaths("t:Scene", folders);
            var prefabs = FindPaths("t:Prefab", folders);
            var data = FindPaths("t:ScriptableObject", folders);

            var index = new UnityAssetIndex
            {
                root = root,
                generatedUtc = DateTime.UtcNow.ToString("O"),
                totalScenes = scenes.Length,
                totalPrefabs = prefabs.Length,
                totalScriptableObjects = data.Length
            };

            Append(index.samples, EvenSample(scenes, 45), "scene");
            Append(index.samples, EvenSample(prefabs, 100), "prefab");
            Append(index.samples, EvenSample(data, 100), "scriptableObject");
            return index;
        }

        private static string[] FindPaths(string filter, string[] folders)
        {
            return AssetDatabase.FindAssets(filter, folders)
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(path => !WorkspaceStoragePaths.IsWorkspaceAsset(path))
                .Distinct()
                .OrderBy(path => path, StringComparer.Ordinal)
                .ToArray();
        }

        private static IEnumerable<string> EvenSample(string[] paths, int max)
        {
            if (paths.Length <= max) return paths;
            var result = new List<string>(max);
            for (var i = 0; i < max; ++i)
            {
                var index = (int)Math.Floor((double)i * paths.Length / max);
                result.Add(paths[index]);
            }
            return result;
        }

        private static void Append(List<AssetReference> output,
            IEnumerable<string> paths, string kind)
        {
            foreach (var path in paths)
            {
                var item = new AssetReference { path = path, kind = kind };
                try
                {
                    var dependencies = AssetDatabase.GetDependencies(path, false);
                    foreach (var dependency in dependencies)
                    {
                        if (dependency.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
                        {
                            if (item.scriptDependencies.Count < 18)
                                item.scriptDependencies.Add(dependency);
                        }
                        else if (dependency.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase))
                        {
                            if (item.linkedPrefabs.Count < 8)
                                item.linkedPrefabs.Add(dependency);
                        }
                    }
                }
                catch (Exception)
                {
                    // Metadata is best-effort; missing dependency data is not a gameplay fact.
                }
                output.Add(item);
            }
        }

        public static string PromptContext(UnityAssetIndex index, int maxCharacters)
        {
            var text = "Unity serialized asset sample: " + index.totalScenes + " scenes, " +
                index.totalPrefabs + " prefabs, " +
                index.totalScriptableObjects + " ScriptableObjects.\n";
            foreach (var item in index.samples)
            {
                var next = item.kind + ": " + item.path +
                    " scripts: [" + string.Join(", ", item.scriptDependencies) + "]" +
                    " prefab-refs: [" + string.Join(", ", item.linkedPrefabs) + "]\n";
                if (text.Length + next.Length > maxCharacters)
                {
                    text += "TRUNCATED: asset index is a sample, not exhaustive.\n";
                    break;
                }
                text += next;
            }
            return text;
        }
    }
}
