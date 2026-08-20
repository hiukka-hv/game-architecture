using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Systems.RemoteConfig;

[assembly: InternalsVisibleTo("UnityArchitect.RemoteConfig.Tests")]

namespace UnityArchitect.Platforms.Unity.RemoteConfig.Editor
{
    [CustomPropertyDrawer(typeof(RemoteConfigKeyAttribute))]
    internal sealed class RemoteConfigKeyDrawer : PropertyDrawer
    {
        public override void OnGUI(
            Rect position,
            SerializedProperty property,
            GUIContent label)
        {
            if (property.propertyType != SerializedPropertyType.String)
            {
                EditorGUI.HelpBox(
                    position,
                    "RemoteConfigKey supports string fields only.",
                    MessageType.Error);
                return;
            }

            RemoteConfigKeyAttribute keyAttribute =
                (RemoteConfigKeyAttribute)attribute;
            RemoteConfigKeyCache.GetOptions(
                keyAttribute.RequiredType,
                property.stringValue,
                out string[] labels,
                out string[] keys,
                out int selectedIndex);

            EditorGUI.BeginProperty(position, label, property);
            int nextIndex = EditorGUI.Popup(
                position,
                label.text,
                selectedIndex,
                labels);
            if (nextIndex >= 0 && nextIndex < keys.Length)
            {
                property.stringValue = keys[nextIndex];
            }
            EditorGUI.EndProperty();
        }
    }

    [InitializeOnLoad]
    internal static class RemoteConfigKeyCache
    {
        private static readonly List<KeyInfo> Keys = new List<KeyInfo>();
        private static readonly Dictionary<RemoteConfigValueType, OptionSet>
            TypedOptions =
                new Dictionary<RemoteConfigValueType, OptionSet>();
        private static readonly Dictionary<string, OptionSet> MissingOptions =
            new Dictionary<string, OptionSet>(StringComparer.Ordinal);
        private static OptionSet _allOptions = OptionSet.Empty;
        private static bool _refreshScheduled;
        private static bool _ready;

        internal static int DiscoveryCount { get; private set; }

        static RemoteConfigKeyCache()
        {
            EditorApplication.projectChanged += ScheduleRefresh;
            ScheduleRefresh();
        }

        public static void GetOptions(
            RemoteConfigValueType? requiredType,
            string current,
            out string[] labels,
            out string[] keys,
            out int selectedIndex)
        {
            OptionSet options = GetOptionSet(requiredType);
            selectedIndex = options.GetIndex(current);
            if (selectedIndex < 0)
            {
                OptionSet baseOptions = options;
                string cacheKey =
                    $"{(requiredType.HasValue ? (int)requiredType.Value : -1)}\n" +
                    current;
                if (!MissingOptions.TryGetValue(cacheKey, out options))
                {
                    options = baseOptions.WithMissing(current);
                    MissingOptions.Add(cacheKey, options);
                }
                selectedIndex = options.Keys.Length - 1;
            }

            labels = options.Labels;
            keys = options.Keys;
        }

        internal static void Invalidate()
        {
            ScheduleRefresh();
        }

        internal static void RefreshForTests()
        {
            Refresh();
        }

        private static void ScheduleRefresh()
        {
            _ready = false;
            if (_refreshScheduled)
            {
                return;
            }

            _refreshScheduled = true;
            EditorApplication.delayCall += Refresh;
        }

        private static void Refresh()
        {
            EditorApplication.delayCall -= Refresh;
            _refreshScheduled = false;
            DiscoveryCount++;
            Keys.Clear();
            TypedOptions.Clear();
            MissingOptions.Clear();

            string[] guids = AssetDatabase.FindAssets(
                "t:RemoteConfigConfig");
            Array.Sort(guids, StringComparer.Ordinal);
            var unique = new HashSet<string>(StringComparer.Ordinal);
            for (int index = 0; index < guids.Length; index++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[index]);
                RemoteConfigConfig config =
                    AssetDatabase.LoadAssetAtPath<RemoteConfigConfig>(path);
                if (config == null)
                {
                    continue;
                }

                for (int entryIndex = 0;
                     entryIndex < config.Entries.Count;
                     entryIndex++)
                {
                    RemoteConfigEntry entry = config.Entries[entryIndex];
                    if (entry == null || string.IsNullOrEmpty(entry.Key))
                    {
                        continue;
                    }

                    string identity = $"{entry.Key}\n{entry.Type}";
                    if (unique.Add(identity))
                    {
                        Keys.Add(new KeyInfo(entry.Key, entry.Type));
                    }
                }
            }

            Keys.Sort((left, right) => string.Compare(
                left.Key,
                right.Key,
                StringComparison.Ordinal));
            _allOptions = BuildOptions(null);
            foreach (RemoteConfigValueType type in
                     Enum.GetValues(typeof(RemoteConfigValueType)))
            {
                TypedOptions[type] = BuildOptions(type);
            }
            _ready = true;
        }

        private static OptionSet GetOptionSet(
            RemoteConfigValueType? requiredType)
        {
            if (!_ready)
            {
                return OptionSet.Loading;
            }

            return requiredType.HasValue &&
                   TypedOptions.TryGetValue(
                       requiredType.Value,
                       out OptionSet typed)
                ? typed
                : _allOptions;
        }

        private static OptionSet BuildOptions(
            RemoteConfigValueType? requiredType)
        {
            int valueCount = 0;
            for (int index = 0; index < Keys.Count; index++)
            {
                if (!requiredType.HasValue ||
                    Keys[index].Type == requiredType.Value)
                {
                    valueCount++;
                }
            }

            var labels = new string[valueCount + 1];
            var keys = new string[valueCount + 1];
            labels[0] = "None";
            keys[0] = string.Empty;
            int optionIndex = 1;
            for (int index = 0; index < Keys.Count; index++)
            {
                KeyInfo info = Keys[index];
                if (requiredType.HasValue && info.Type != requiredType.Value)
                {
                    continue;
                }

                labels[optionIndex] = $"{info.Key}  [{info.Type}]";
                keys[optionIndex] = info.Key;
                optionIndex++;
            }

            return new OptionSet(labels, keys);
        }

        private readonly struct KeyInfo
        {
            public string Key { get; }
            public RemoteConfigValueType Type { get; }

            public KeyInfo(string key, RemoteConfigValueType type)
            {
                Key = key;
                Type = type;
            }
        }

        private sealed class OptionSet
        {
            public static readonly OptionSet Empty =
                new OptionSet(new[] { "None" }, new[] { string.Empty });
            public static readonly OptionSet Loading =
                new OptionSet(
                    new[] { "None (keys loading)" },
                    new[] { string.Empty });

            private readonly Dictionary<string, int> _indices;

            public string[] Labels { get; }
            public string[] Keys { get; }

            public OptionSet(string[] labels, string[] keys)
            {
                Labels = labels;
                Keys = keys;
                _indices = new Dictionary<string, int>(
                    keys.Length,
                    StringComparer.Ordinal);
                for (int index = 0; index < keys.Length; index++)
                {
                    if (!_indices.ContainsKey(keys[index]))
                    {
                        _indices.Add(keys[index], index);
                    }
                }
            }

            public int GetIndex(string key)
            {
                return _indices.TryGetValue(
                    key ?? string.Empty,
                    out int index)
                    ? index
                    : -1;
            }

            public OptionSet WithMissing(string key)
            {
                var labels = new string[Labels.Length + 1];
                var keys = new string[Keys.Length + 1];
                Array.Copy(Labels, labels, Labels.Length);
                Array.Copy(Keys, keys, Keys.Length);
                labels[labels.Length - 1] = $"Missing: {key}";
                keys[keys.Length - 1] = key;
                return new OptionSet(labels, keys);
            }
        }
    }
}
