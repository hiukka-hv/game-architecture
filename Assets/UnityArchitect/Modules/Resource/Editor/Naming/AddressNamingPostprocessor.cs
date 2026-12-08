using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.AddressableAssets.Settings;

namespace UnityArchitect.Platforms.Unity.Resource.Editor
{
    /// <summary>
    /// Keeps the file-name address rule as assets are imported, renamed or moved and as entries are added in the
    /// project's Addressables settings, and updates serialized references to the addresses it changes. Changes are batched to the next editor update so the rule never runs inside
    /// an import or an Addressables event. Editor main thread only.
    /// </summary>
    [InitializeOnLoad]
    internal sealed class AddressNamingPostprocessor : AssetPostprocessor
    {
        private static readonly HashSet<string> Pending = new HashSet<string>();
        private static bool _scheduled;
        private static bool _applying;

        static AddressNamingPostprocessor()
        {
            AddressableAssetSettings.OnModificationGlobal += OnAddressablesModified;
        }

        private static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved,
            string[] movedFrom)
        {
            Queue(imported.Concat(moved));
        }

        private static void OnAddressablesModified(AddressableAssetSettings settings,
            AddressableAssetSettings.ModificationEvent change, object data)
        {
            if (_applying || settings != AddressNaming.ProjectSettings ||
                (change != AddressableAssetSettings.ModificationEvent.EntryCreated &&
                 change != AddressableAssetSettings.ModificationEvent.EntryAdded &&
                 change != AddressableAssetSettings.ModificationEvent.EntryMoved))
            {
                return;
            }

            IEnumerable<AddressableAssetEntry> entries = data is IEnumerable<AddressableAssetEntry> many ? many
                : data is AddressableAssetEntry one ? new[] { one } : Enumerable.Empty<AddressableAssetEntry>();
            Queue(entries.Where(entry => entry != null).Select(entry => entry.AssetPath));
        }

        private static void Queue(IEnumerable<string> paths)
        {
            if (!AddressNamingSettings.instance.Enabled)
            {
                return;
            }

            foreach (string path in paths)
            {
                if (!string.IsNullOrEmpty(path))
                {
                    Pending.Add(path);
                }
            }

            if (Pending.Count > 0 && !_scheduled)
            {
                _scheduled = true;
                EditorApplication.delayCall += Flush;
            }
        }

        private static void Flush()
        {
            _scheduled = false;
            string[] paths = Pending.ToArray();
            Pending.Clear();
            AddressableAssetSettings settings = AddressNaming.ProjectSettings;
            if (settings == null || !AddressNamingSettings.instance.Enabled)
            {
                return;
            }

            IReadOnlyList<AddressRename> renames =
                AddressNaming.PlanFor(settings, AddressNamingSettings.instance.ManualLabel, paths);
            if (renames.Count == 0)
            {
                return;
            }

            _applying = true;
            try
            {
                AddressNaming.Apply(settings, renames);
                WarnAboutSharedAddresses(settings, renames);
                IReadOnlyDictionary<string, string> changed = AddressReferences.Renames(renames);
                if (changed.Count > 0)
                {
                    // Flush unsaved edits first so the rewrite never loses them, then reimport what it changed.
                    AssetDatabase.SaveAssets();
                    foreach (string path in AddressReferences.RewriteProject(changed))
                    {
                        AssetDatabase.ImportAsset(path);
                    }
                }
            }
            finally
            {
                _applying = false;
            }
        }

        // Two assets with one address load unpredictably; say so as soon as the rule creates the clash.
        private static void WarnAboutSharedAddresses(AddressableAssetSettings settings,
            IReadOnlyList<AddressRename> renames)
        {
            var created = new HashSet<string>(renames.Select(rename => rename.NewAddress));
            foreach (KeyValuePair<string, IReadOnlyList<string>> shared in
                AddressNaming.Duplicates(settings, System.Array.Empty<AddressRename>()))
            {
                if (created.Contains(shared.Key))
                {
                    UnityEngine.Debug.LogWarning($"Addressable address '{shared.Key}' is used by " +
                        $"{string.Join(", ", shared.Value)}. Rename one file so each address is unique.");
                }
            }
        }
    }
}
