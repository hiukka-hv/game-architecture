using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Localization.Editor
{
    /// <summary>
    /// Puts a <see cref="LocalizedFontProfile"/>'s default font into the prefabs of the project that owns the profile,
    /// so the Editor shows the font play shows; the profile still swaps fonts per locale at runtime. The project is
    /// the profile's <c>Assets/Game/&lt;Project&gt;</c> folder (else the profile's own folder). A text keeps its look:
    /// a material named after the old font (<c>OldFont Outline</c>) moves to the new font's material of the same suffix
    /// when one exists next to the font, otherwise to the font's default material. Editor only, main thread.
    /// </summary>
    internal static class LocalizedFontPrefabs
    {
        /// <summary>The folder whose prefabs belong to the profile's project.</summary>
        internal static string ProjectFolder(LocalizedFontProfile profile)
        {
            string path = AssetDatabase.GetAssetPath(profile).Replace('\\', '/');
            string[] parts = path.Split('/');
            if (parts.Length > 3 && parts[0] == "Assets" && parts[1] == "Game")
            {
                return string.Join("/", parts, 0, 3);
            }

            return Path.GetDirectoryName(path)?.Replace('\\', '/');
        }

        /// <summary>Texts in the project's prefabs whose font is not the profile's default font.</summary>
        internal static List<string> FindMismatches(LocalizedFontProfile profile, ICollection<string> only = null)
        {
            var found = new List<string>();
            TMP_FontAsset font = DefaultFont(profile);
            foreach (string path in PrefabPaths(profile, only))
            {
                GameObject root = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                found.AddRange(root.GetComponentsInChildren<TMP_Text>(true)
                    .Where(text => text.font != font)
                    .Select(text => $"{path}: {text.name}"));
            }

            return found;
        }

        /// <summary>Gives every text in the project's prefabs the default font; returns the texts it changed.</summary>
        internal static List<string> Apply(LocalizedFontProfile profile, ICollection<string> only = null)
        {
            var changed = new List<string>();
            TMP_FontAsset font = DefaultFont(profile);
            foreach (string path in PrefabPaths(profile, only))
            {
                GameObject root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    bool dirty = false;
                    foreach (TMP_Text text in root.GetComponentsInChildren<TMP_Text>(true))
                    {
                        Material material = MatchMaterial(text.fontSharedMaterial, text.font, font);
                        if (text.font == font && text.fontSharedMaterial == material)
                        {
                            continue;
                        }

                        text.font = font;
                        text.fontSharedMaterial = material;
                        EditorUtility.SetDirty(text);
                        changed.Add($"{path}: {text.name}");
                        dirty = true;
                    }

                    if (dirty)
                    {
                        PrefabUtility.SaveAsPrefabAsset(root, path);
                    }
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(root);
                }
            }

            return changed;
        }

        private static TMP_FontAsset DefaultFont(LocalizedFontProfile profile)
        {
            if (profile == null)
            {
                throw new ArgumentNullException(nameof(profile));
            }

            TMP_FontAsset font = new SerializedObject(profile).FindProperty("defaultFont")
                .objectReferenceValue as TMP_FontAsset;
            if (font == null)
            {
                throw new InvalidOperationException($"Font profile '{profile.name}' has no default font.");
            }

            return font;
        }

        private static IEnumerable<string> PrefabPaths(LocalizedFontProfile profile, ICollection<string> only)
        {
            string folder = ProjectFolder(profile);
            return AssetDatabase.FindAssets("t:Prefab", new[] { folder })
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(path => only == null || only.Count == 0 || only.Contains(path))
                .Distinct()
                .OrderBy(path => path, StringComparer.Ordinal);
        }

        private static Material MatchMaterial(Material current, TMP_FontAsset oldFont, TMP_FontAsset newFont)
        {
            if (current == null || oldFont == null || !current.name.StartsWith(oldFont.name, StringComparison.Ordinal))
            {
                return current != null && current.mainTexture == newFont.atlasTexture ? current : newFont.material;
            }

            string suffix = current.name.Substring(oldFont.name.Length);
            if (suffix.Length == 0 || suffix == " Material")
            {
                return newFont.material;
            }

            string folder = Path.GetDirectoryName(AssetDatabase.GetAssetPath(newFont))?.Replace('\\', '/');
            Material match = AssetDatabase.FindAssets("t:Material", new[] { folder })
                .Select(guid => AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid)))
                .FirstOrDefault(candidate => candidate != null && candidate.name == newFont.name + suffix);
            return match != null ? match : newFont.material;
        }
    }
}
