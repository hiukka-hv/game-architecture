using System.Collections.Generic;
using UnityEditor;
using UnityEditor.AddressableAssets.Settings;
using UnityEngine;

namespace Game.Gameplay.Editor
{
    /// <summary>
    /// The last level check of a catalog or mode, kept until the user presses Refresh, so inspectors stay fast with
    /// many levels. A result is stale once its asset or the project's Addressables changed after it was taken.
    /// Editor main thread only.
    /// </summary>
    internal static class LevelCheckCache
    {
        private static readonly Dictionary<Object, CatalogCheck> Catalogs = new Dictionary<Object, CatalogCheck>();
        private static readonly Dictionary<Object, ModeCheck> Modes = new Dictionary<Object, ModeCheck>();
        private static int _projectVersion;

        [InitializeOnLoadMethod]
        private static void Watch()
        {
            EditorApplication.projectChanged += () => _projectVersion++;
            AddressableAssetSettings.OnModificationGlobal += (settings, change, data) => _projectVersion++;
        }

        /// <summary>The last check of <paramref name="catalog"/>, or null before the first Refresh.</summary>
        public static CatalogCheck Catalog(LevelCatalog catalog) =>
            catalog != null && Catalogs.TryGetValue(catalog, out CatalogCheck check) ? check : null;

        public static CatalogCheck RefreshCatalog(LevelCatalog catalog)
        {
            var check = new CatalogCheck(catalog, Signature(catalog));
            Catalogs[catalog] = check;
            return check;
        }

        public static ModeCheck Mode(LevelModeDefinition mode) =>
            mode != null && Modes.TryGetValue(mode, out ModeCheck check) ? check : null;

        public static ModeCheck RefreshMode(LevelModeDefinition mode)
        {
            var check = new ModeCheck(LevelModeValidator.Check(mode), Signature(mode, mode.Levels));
            Modes[mode] = check;
            if (mode.Levels != null)
            {
                RefreshCatalog(mode.Levels);
            }

            return check;
        }

        public static bool IsStale(CatalogCheck check, LevelCatalog catalog) =>
            check == null || check.Signature != Signature(catalog);

        public static bool IsStale(ModeCheck check, LevelModeDefinition mode) =>
            check == null || check.Signature != Signature(mode, mode.Levels);

        private static string Signature(params Object[] assets)
        {
            var text = new System.Text.StringBuilder(_projectVersion.ToString());
            foreach (Object asset in assets)
            {
                text.Append('|').Append(asset == null ? string.Empty : EditorJsonUtility.ToJson(asset));
            }

            return text.ToString();
        }

        /// <summary>The address and prefab of every catalog level at the time of the check.</summary>
        internal sealed class CatalogCheck
        {
            public CatalogCheck(LevelCatalog catalog, string signature)
            {
                Signature = signature;
                Addresses = new string[catalog.Count];
                Prefabs = new GameObject[catalog.Count];
                try
                {
                    for (int index = 0; index < Addresses.Length; index++)
                    {
                        Addresses[index] = catalog.AddressAt(index + 1);
                        Prefabs[index] = LevelEditorActions.PrefabAt(Addresses[index]);
                        if (Prefabs[index] == null)
                        {
                            Missing.Add(index + 1);
                        }
                    }
                }
                catch (System.FormatException)
                {
                    FormatError = "The address format is malformed; use {0} for the level number, e.g. Level{0}.";
                }
            }

            public string Signature { get; }
            public string[] Addresses { get; }
            public GameObject[] Prefabs { get; }
            public List<int> Missing { get; } = new List<int>();
            public string FormatError { get; }
        }

        internal sealed class ModeCheck
        {
            public ModeCheck(IReadOnlyList<string> issues, string signature)
            {
                Issues = issues;
                Signature = signature;
            }

            public IReadOnlyList<string> Issues { get; }
            public string Signature { get; }
        }
    }
}
