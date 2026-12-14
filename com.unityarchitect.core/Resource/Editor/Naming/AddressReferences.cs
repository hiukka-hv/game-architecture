using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace UnityArchitect.Platforms.Unity.Resource.Editor
{
    /// <summary>
    /// Keeps serialized references valid when addresses change: replaces string values in assets, prefabs and scenes
    /// that equal an old address. Code constants are not touched. Stateless; editor main thread only.
    /// </summary>
    public static class AddressReferences
    {
        private static readonly string[] SerializedExtensions = { ".asset", ".prefab", ".unity" };

        /// <summary>Old address to new address, for addresses that were names of their own (not folder paths).</summary>
        public static IReadOnlyDictionary<string, string> Renames(IEnumerable<AddressRename> renames)
        {
            var map = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (AddressRename rename in renames)
            {
                if (!string.IsNullOrEmpty(rename.OldAddress) && rename.OldAddress != rename.NewAddress &&
                    !map.ContainsKey(rename.OldAddress))
                {
                    map[rename.OldAddress] = rename.NewAddress;
                }
            }

            return map;
        }

        /// <summary>
        /// Replaces serialized YAML string values that equal an old address; returns the new text and how many values
        /// changed. Only whole values match, so 'scenes/menu' never changes 'scenes/menu-dark'.
        /// </summary>
        public static string RewriteReferences(string text, IReadOnlyDictionary<string, string> renames, out int count)
        {
            int changed = 0;
            string result = Regex.Replace(text, @"(?m)^(?<key>\s*(?:- )?[\w ]*:? ?)(?<quote>['""]?)(?<value>[^'""\r\n]+)\k<quote>(?<end>\r?)$",
                match =>
                {
                    if (!renames.TryGetValue(match.Groups["value"].Value, out string replacement))
                    {
                        return match.Value;
                    }

                    changed++;
                    return match.Groups["key"].Value + match.Groups["quote"].Value + replacement +
                        match.Groups["quote"].Value + match.Groups["end"].Value;
                });
            count = changed;
            return result;
        }

        public static IReadOnlyList<string> RewriteProject(IReadOnlyDictionary<string, string> renames)
        {
            var files = new List<string>();
            foreach (string path in Directory.EnumerateFiles("Assets", "*.*", SearchOption.AllDirectories))
            {
                string normalized = path.Replace('\\', '/');
                if (!SerializedExtensions.Contains(Path.GetExtension(normalized)) ||
                    normalized.StartsWith("Assets/AddressableAssetsData/", StringComparison.Ordinal))
                {
                    continue;
                }

                string text = File.ReadAllText(normalized);
                string rewritten = RewriteReferences(text, renames, out int count);
                if (count > 0)
                {
                    File.WriteAllText(normalized, rewritten, new UTF8Encoding(false));
                    files.Add(normalized);
                }
            }

            return files;
        }
    }
}
