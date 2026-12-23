using System;
using System.Collections.Generic;
using System.Linq;
using UnityArchitect.Platforms.Unity.Automation.Editor;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEngine;

namespace Game.Editor
{
    internal sealed class AddressablesRegisterCommand : IUnityAutomationCommand
    {
        public string Name => "addressables.register";

        public UnityAutomationCommandResult Execute(string argumentsJson)
        {
            Arguments arguments = JsonUtility.FromJson<Arguments>(argumentsJson);
            var manifest = AssetDatabase.LoadAssetAtPath<AddressablesManifest>(arguments.manifest);
            string problem = manifest == null
                ? $"No AddressablesManifest at '{arguments.manifest}'."
                : ValidateManifestPath(arguments.manifest);
            EntryArgument[] entries = arguments.entries ?? Array.Empty<EntryArgument>();
            var registering = new HashSet<string>(entries.Select(entry => AssetDatabase.AssetPathToGUID(entry.asset)),
                StringComparer.Ordinal);
            var added = new List<AddressablesManifest.Entry>();
            foreach (EntryArgument entry in entries)
            {
                if (problem != null)
                {
                    break;
                }

                problem = Validate(entry, manifest, registering, out AddressablesManifest.Entry value);
                if (problem == null)
                {
                    added.Add(value);
                }
            }

            if (problem != null || added.Count == 0)
            {
                return UnityAutomationCommandResult.Fail(problem ?? "No entries to register.");
            }

            Undo.RecordObject(manifest, "Register Addressables");
            manifest.Replace(manifest.Entries.Concat(added));
            EditorUtility.SetDirty(manifest);
            AssetDatabase.SaveAssetIfDirty(manifest);
            var output = new Output { manifest = arguments.manifest, changes = AddressablesSync.Sync().ToList() };
            output.drift = AddressablesSync.FindDrift().ToList();
            string json = JsonUtility.ToJson(output);
            return output.drift.Count == 0
                ? UnityAutomationCommandResult.Pass($"Registered {added.Count} assets; Addressables match.", json)
                : UnityAutomationCommandResult.Fail(
                    "Registered, but Addressables still drift from the manifests.", json);
        }

        private static string ValidateManifestPath(string path)
        {
            string file = System.IO.Path.GetFileName(path);
            bool inEditor = path.Replace('\\', '/').Contains("/Editor/");
            return inEditor && file.EndsWith("AddressablesManifest.asset", StringComparison.Ordinal)
                ? null
                : $"D10: '{path}' is not an owner manifest (<Owner>/Editor/<Owner>AddressablesManifest.asset).";
        }

        private static string Validate(EntryArgument argument, AddressablesManifest manifest,
            ISet<string> registering, out AddressablesManifest.Entry entry)
        {
            entry = null;
            UnityEngine.Object asset = AssetDatabase.LoadMainAssetAtPath(argument.asset);
            if (asset == null || string.IsNullOrWhiteSpace(argument.group))
            {
                return $"Entry '{argument.asset}' needs an existing asset and a group.";
            }

            if (manifest.Entries.Any(listed => listed.Asset == asset))
            {
                return $"'{argument.asset}' is already in the manifest.";
            }

            string unlisted = UnlistedEntries(argument.group, registering);
            if (unlisted != null)
            {
                return unlisted;
            }

            entry = new AddressablesManifest.Entry(asset, argument.group.Trim());
            return null;
        }

        private static string UnlistedEntries(string groupName, ISet<string> registering)
        {
            AddressableAssetGroup group = AddressableAssetSettingsDefaultObject.Settings?.FindGroup(groupName);
            if (group == null)
            {
                return null;
            }

            var listed = new HashSet<string>(
                AddressablesSync.Collect(AddressablesSync.FindManifests()).Select(value => value.Guid),
                StringComparer.Ordinal);
            int unlisted = CountUnlisted(group.entries.Select(value => value.guid), listed, registering);
            return unlisted == 0
                ? null
                : $"Group '{groupName}' has {unlisted} entries no manifest lists; Sync would remove them. Run " +
                  "Tools > Unity Architect > Create Addressables Manifests From Groups for its owner first.";
        }

        internal static int CountUnlisted(IEnumerable<string> groupGuids, ISet<string> listed,
            ISet<string> registering) =>
            groupGuids.Count(guid => !listed.Contains(guid) && !registering.Contains(guid));

        [Serializable]
        private sealed class Arguments
        {
            public string manifest;
            public EntryArgument[] entries;
        }

        [Serializable]
        private sealed class EntryArgument
        {
            public string asset;
            public string group;
        }

        [Serializable]
        private sealed class Output
        {
            public string manifest;
            public List<string> changes;
            public List<string> drift;
        }
    }
}
