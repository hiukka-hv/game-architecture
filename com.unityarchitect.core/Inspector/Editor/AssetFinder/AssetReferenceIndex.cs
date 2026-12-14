using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;

namespace UnityArchitect.Platforms.Unity.Inspector.Editor
{
    /// <summary>
    /// Direct dependencies of every asset under Assets, in both directions. It is built on request and marked stale
    /// when assets change; it is never rebuilt behind the user's back.
    /// </summary>
    internal sealed class AssetReferenceIndex
    {
        private static readonly string[] None = Array.Empty<string>();

        private readonly Dictionary<string, string[]> _uses;
        private readonly Dictionary<string, List<string>> _usedBy;

        internal AssetReferenceIndex(IReadOnlyDictionary<string, string[]> uses)
        {
            _uses = new Dictionary<string, string[]>(StringComparer.Ordinal);
            _usedBy = new Dictionary<string, List<string>>(StringComparer.Ordinal);
            foreach (KeyValuePair<string, string[]> pair in uses)
            {
                string[] targets = pair.Value.Where(path => path != pair.Key).ToArray();
                _uses[pair.Key] = targets;
                foreach (string target in targets)
                {
                    if (!_usedBy.TryGetValue(target, out List<string> users))
                    {
                        users = new List<string>();
                        _usedBy.Add(target, users);
                    }

                    users.Add(pair.Key);
                }
            }

            foreach (List<string> users in _usedBy.Values)
            {
                users.Sort(StringComparer.OrdinalIgnoreCase);
            }
        }

        public IEnumerable<string> Assets => _uses.Keys;
        public int Count => _uses.Count;

        public IReadOnlyList<string> Uses(string path)
        {
            return _uses.TryGetValue(path, out string[] targets) ? targets : None;
        }

        public IReadOnlyList<string> UsedBy(string path)
        {
            return _usedBy.TryGetValue(path, out List<string> users) ? (IReadOnlyList<string>)users : None;
        }

        /// <summary>Returns null when the user cancels.</summary>
        public static AssetReferenceIndex Build()
        {
            string[] paths = AssetDatabase.GetAllAssetPaths()
                .Where(path => path.StartsWith("Assets/", StringComparison.Ordinal) && !AssetDatabase.IsValidFolder(path))
                .ToArray();
            Dictionary<string, string[]> uses = new Dictionary<string, string[]>(StringComparer.Ordinal);
            try
            {
                for (int index = 0; index < paths.Length; index++)
                {
                    if (index % 50 == 0 && EditorUtility.DisplayCancelableProgressBar(
                            "Asset Finder", paths[index], (float)index / paths.Length))
                    {
                        return null;
                    }

                    uses[paths[index]] = AssetDatabase.GetDependencies(paths[index], false);
                }
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }

            return new AssetReferenceIndex(uses);
        }
    }

    internal sealed class AssetReferenceIndexWatcher : AssetPostprocessor
    {
        /// <summary>Incremented whenever assets change, so an open window can mark its index stale.</summary>
        public static int Revision { get; private set; }

        private static void OnPostprocessAllAssets(
            string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            if (imported.Length + deleted.Length + moved.Length > 0)
            {
                Revision++;
            }
        }
    }
}
