using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Resource.Editor
{
    [InitializeOnLoad]
    internal static class ResourceAddressEditorUtility
    {
        private static ResourceOption[] _snapshot;

        static ResourceAddressEditorUtility()
        {
            EditorApplication.projectChanged += InvalidateCache;
            AddressableAssetSettings.OnModificationGlobal +=
                HandleAddressablesModification;
        }

        internal static bool TryGetCachedOptions(
            Type assetType,
            string addressPrefix,
            out ResourceOption[] options)
        {
            if (_snapshot == null)
            {
                options = Array.Empty<ResourceOption>();
                return false;
            }

            options = Filter(_snapshot, assetType, addressPrefix);
            return true;
        }

        internal static ResourceOption[] GetOptions(
            Type assetType,
            string addressPrefix)
        {
            _snapshot ??= BuildSnapshot();
            return Filter(_snapshot, assetType, addressPrefix);
        }

        internal static int CountMatches(
            ResourceOption[] options,
            string address)
        {
            int count = 0;
            for (int index = 0; index < options.Length; index++)
            {
                if (string.Equals(
                        options[index].Address,
                        address,
                        StringComparison.Ordinal))
                {
                    count++;
                }
            }

            return count;
        }

        internal static bool MatchesSearch(
            string address,
            string display,
            string detail,
            string search)
        {
            if (string.IsNullOrWhiteSpace(search))
            {
                return true;
            }

            return Contains(address, search) ||
                   Contains(display, search) ||
                   Contains(detail, search);
        }

        internal static object GetSnapshotForTests()
        {
            _snapshot ??= BuildSnapshot();
            return _snapshot;
        }

        internal static void InvalidateCache()
        {
            _snapshot = null;
        }

        internal static void ApplySelection(
            UnityEngine.Object[] targets,
            string propertyPath,
            string value)
        {
            Undo.RecordObjects(targets, "Select Resource Address");
            for (int index = 0; index < targets.Length; index++)
            {
                UnityEngine.Object target = targets[index];
                if (target == null)
                {
                    continue;
                }

                SerializedObject serialized = new SerializedObject(target);
                serialized.Update();
                SerializedProperty property =
                    serialized.FindProperty(propertyPath);
                if (property == null ||
                    property.propertyType != SerializedPropertyType.String)
                {
                    continue;
                }

                property.stringValue = value ?? string.Empty;
                serialized.ApplyModifiedProperties();
                EditorUtility.SetDirty(target);
            }
        }

        private static ResourceOption[] BuildSnapshot()
        {
            AddressableAssetSettings settings =
                AddressableAssetSettingsDefaultObject.Settings;
            if (settings == null)
            {
                return Array.Empty<ResourceOption>();
            }

            List<ResourceOption> options = new List<ResourceOption>();
            IReadOnlyList<AddressableAssetGroup> groups = settings.groups;
            for (int groupIndex = 0;
                 groupIndex < groups.Count;
                 groupIndex++)
            {
                AddressableAssetGroup group = groups[groupIndex];
                if (group == null)
                {
                    continue;
                }

                foreach (AddressableAssetEntry entry in group.entries)
                {
                    if (entry == null || string.IsNullOrWhiteSpace(entry.address))
                    {
                        continue;
                    }

                    string path = AssetDatabase.GUIDToAssetPath(entry.guid);
                    UnityEngine.Object asset =
                        AssetDatabase.LoadMainAssetAtPath(path);
                    if (asset == null)
                    {
                        continue;
                    }

                    options.Add(new ResourceOption(
                        entry.address,
                        asset.name,
                        $"{group.Name}  ·  {path}",
                        asset.GetType()));
                }
            }

            options.Sort((left, right) => string.Compare(
                left.Address,
                right.Address,
                StringComparison.OrdinalIgnoreCase));
            return options.ToArray();
        }

        private static ResourceOption[] Filter(
            ResourceOption[] options,
            Type assetType,
            string addressPrefix)
        {
            string prefix = addressPrefix ?? string.Empty;
            List<ResourceOption> filtered = new List<ResourceOption>();
            for (int index = 0; index < options.Length; index++)
            {
                ResourceOption option = options[index];
                if (!assetType.IsAssignableFrom(option.AssetType) ||
                    (!string.IsNullOrEmpty(prefix) &&
                     !option.Address.StartsWith(
                         prefix,
                         StringComparison.Ordinal)))
                {
                    continue;
                }

                filtered.Add(option);
            }

            return filtered.ToArray();
        }

        private static bool Contains(string value, string search) =>
            !string.IsNullOrEmpty(value) &&
            value.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0;

        private static void HandleAddressablesModification(
            AddressableAssetSettings settings,
            AddressableAssetSettings.ModificationEvent modificationEvent,
            object eventData) => InvalidateCache();

        internal readonly struct ResourceOption
        {
            public string Address { get; }
            public string Display { get; }
            public string Detail { get; }
            public Type AssetType { get; }

            public ResourceOption(
                string address,
                string display,
                string detail,
                Type assetType)
            {
                Address = address;
                Display = display;
                Detail = detail;
                AssetType = assetType;
            }
        }
    }
}
