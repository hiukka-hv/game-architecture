using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;

namespace Game.Editor
{
    /// <summary>File-level helpers of Game Setup: package paths, content hashes, GUID scans and GUID remapping.</summary>
    internal static class GameSetupFiles
    {
        private static readonly Regex GuidToken = new Regex("(?<![0-9a-f])[0-9a-f]{32}(?![0-9a-f])");

        /// <summary>The file on disk behind an asset path, also for a read-only package.</summary>
        internal static string FullPath(string assetPath)
        {
            PackageInfo package = assetPath.StartsWith("Packages/", StringComparison.Ordinal)
                ? PackageInfo.FindForAssetPath(assetPath)
                : null;
            if (package == null)
            {
                return Path.GetFullPath(assetPath);
            }

            string relative = assetPath.Substring(package.assetPath.Length).TrimStart('/');
            return Path.Combine(package.resolvedPath, relative);
        }

        internal static bool IsText(byte[] content)
        {
            return content.Length >= 5 && content[0] == '%' && content[1] == 'Y' && content[2] == 'A' &&
                   content[3] == 'M' && content[4] == 'L';
        }

        /// <summary>A hash of the content that ignores line endings, so a checkout's CRLF does not look like an edit.</summary>
        internal static string Hash(byte[] content)
        {
            byte[] normalized = IsText(content)
                ? Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(content).Replace("\r\n", "\n"))
                : content;
            using (SHA1 sha = SHA1.Create())
            {
                return BitConverter.ToString(sha.ComputeHash(normalized)).Replace("-", string.Empty);
            }
        }

        internal static string HashOfAsset(string assetPath)
        {
            string full = FullPath(assetPath);
            return File.Exists(full) ? Hash(File.ReadAllBytes(full)) : null;
        }

        /// <summary>
        /// Every asset GUID the text of an asset names, with or without a <c>guid:</c> label: a UI Navigation catalog
        /// keeps its popups as bare GUIDs. Returns nothing for a binary asset.
        /// </summary>
        internal static IEnumerable<string> GuidsIn(string assetPath)
        {
            string full = FullPath(assetPath);
            if (!File.Exists(full))
            {
                yield break;
            }

            byte[] content = File.ReadAllBytes(full);
            if (!IsText(content))
            {
                yield break;
            }

            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (Match match in GuidToken.Matches(Encoding.UTF8.GetString(content)))
            {
                if (seen.Add(match.Value) && !string.IsNullOrEmpty(AssetDatabase.GUIDToAssetPath(match.Value)))
                {
                    yield return match.Value;
                }
            }
        }

        /// <summary>Replaces every GUID in <paramref name="map"/> with its copy's GUID.</summary>
        internal static string Remap(string text, IReadOnlyDictionary<string, string> map)
        {
            return GuidToken.Replace(text, match => map.TryGetValue(match.Value, out string copy) ? copy : match.Value);
        }

        /// <summary>The meta file of a copy: the source's importer settings under the copy's own GUID.</summary>
        internal static string MetaFor(string sourceMeta, string copyGuid)
        {
            return Regex.Replace(sourceMeta, "(?m)^guid: [0-9a-f]{32}", "guid: " + copyGuid);
        }

        /// <summary>Renames the main object of a ScriptableObject asset so it matches the copy's file name.</summary>
        internal static string RenameMainObject(string text, string sourceName, string copyName)
        {
            var pattern = new Regex("(?m)^  m_Name: " + Regex.Escape(sourceName) + "(\r?)$");
            return pattern.Replace(text, "  m_Name: " + copyName + "$1", 1);
        }
    }
}
