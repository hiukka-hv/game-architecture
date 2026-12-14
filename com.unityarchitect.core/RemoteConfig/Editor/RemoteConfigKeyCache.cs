using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEditor;
using UnityEditorInternal;
using UnityArchitect.Platforms.Unity.EditorUi;
using UnityArchitect.Systems.RemoteConfig;

namespace UnityArchitect.Platforms.Unity.RemoteConfig.Editor
{
    [InitializeOnLoad]
    internal static class RemoteConfigKeyCache
    {
        private static readonly List<KeyInfo> Keys = new List<KeyInfo>();
        private static readonly Dictionary<RemoteConfigValueType, OptionSet>
            TypedOptions =
                new Dictionary<RemoteConfigValueType, OptionSet>();
        private static OptionSet _allOptions = OptionSet.Empty;
        private static bool _refreshScheduled;
        private static bool _ready;

        internal static int DiscoveryCount { get; private set; }

        /// <summary>The project's only Remote Config asset, or null when there is none or more than one.</summary>
        internal static RemoteConfigConfig SoleConfig { get; private set; }

        static RemoteConfigKeyCache()
        {
            EditorApplication.projectChanged += ScheduleRefresh;
            Undo.undoRedoPerformed += ScheduleRefresh;
            Undo.postprocessModifications += OnModifications;
            ScheduleRefresh();
        }

        private static readonly Dictionary<RemoteConfigConfig, Dictionary<int, OptionSet>> ScopedOptions =
            new Dictionary<RemoteConfigConfig, Dictionary<int, OptionSet>>();

        internal static bool TryGetScopedOptionSet(RemoteConfigConfig config,
            RemoteConfigValueType? requiredType, out OptionSet options)
        {
            options = OptionSet.Empty;
            if (config == null)
            {
                return true;
            }
            if (!_ready)
            {
                options = OptionSet.Loading;
                return false;
            }
            if (!ScopedOptions.TryGetValue(config, out Dictionary<int, OptionSet> types))
            {
                types = new Dictionary<int, OptionSet>();
                ScopedOptions.Add(config, types);
            }
            int typeKey = requiredType.HasValue ? (int)requiredType.Value : -1;
            if (!types.TryGetValue(typeKey, out options))
            {
                options = BuildOptions(requiredType, config);
                types.Add(typeKey, options);
            }
            return true;
        }

        internal static OptionSet GetFreshOptions(RemoteConfigConfig config, RemoteConfigValueType? requiredType)
        {
            if (config == null)
            {
                return OptionSet.Empty;
            }
            List<KeyInfo> keys = new List<KeyInfo>();
            foreach (RemoteConfigEntry entry in config.Entries)
            {
                if (entry != null && !string.IsNullOrEmpty(entry.Key))
                {
                    keys.Add(new KeyInfo(entry.Key, entry.Type, config));
                }
            }
            return BuildOptions(requiredType, config, keys);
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
            labels = options.Labels;
            keys = options.Keys;
        }

        public static bool TryGetOptions(
            RemoteConfigValueType? requiredType,
            out string[] keys,
            out RemoteConfigValueType[] types)
        {
            if (!TryGetOptionSet(requiredType, out OptionSet options))
            {
                keys = Array.Empty<string>();
                types = Array.Empty<RemoteConfigValueType>();
                return false;
            }

            keys = options.Keys;
            types = options.Types;
            return true;
        }

        public static bool TryGetOptionSet(RemoteConfigValueType? requiredType, out OptionSet options)
        {
            if (!_ready)
            {
                options = OptionSet.Loading;
                return false;
            }

            options = GetOptionSet(requiredType);
            return true;
        }

        internal static void Invalidate()
        {
            ScheduleRefresh();
        }

        internal static void RefreshForTests()
        {
            Refresh();
        }

        private static UndoPropertyModification[] OnModifications(UndoPropertyModification[] modifications)
        {
            foreach (UndoPropertyModification modification in modifications)
            {
                if (modification.currentValue.target is RemoteConfigConfig)
                {
                    ScheduleRefresh();
                    break;
                }
            }
            return modifications;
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
            ScopedOptions.Clear();
            TypedOptions.Clear();

            string[] guids = AssetDatabase.FindAssets("t:RemoteConfigConfig");
            Array.Sort(guids, StringComparer.Ordinal);
            SoleConfig = guids.Length == 1
                ? AssetDatabase.LoadAssetAtPath<RemoteConfigConfig>(AssetDatabase.GUIDToAssetPath(guids[0]))
                : null;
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

                    Keys.Add(new KeyInfo(entry.Key, entry.Type, config));
                }
            }

            Keys.Sort((left, right) => string.Compare(left.Key, right.Key, StringComparison.Ordinal));
            _allOptions = BuildOptions(null);
            foreach (RemoteConfigValueType type in
                     Enum.GetValues(typeof(RemoteConfigValueType)))
            {
                TypedOptions[type] = BuildOptions(type);
            }
            _ready = true;
            InternalEditorUtility.RepaintAllViews();
        }

        private static OptionSet GetOptionSet(RemoteConfigValueType? requiredType)
        {
            if (!_ready)
            {
                return OptionSet.Loading;
            }

            return requiredType.HasValue &&
                   TypedOptions.TryGetValue(requiredType.Value, out OptionSet typed)
                ? typed
                : _allOptions;
        }

        private static OptionSet BuildOptions(
            RemoteConfigValueType? requiredType,
            RemoteConfigConfig config = null,
            IReadOnlyList<KeyInfo> source = null)
        {
            source = source ?? Keys;
            Dictionary<string, int> counts = new Dictionary<string, int>(StringComparer.Ordinal);
            HashSet<string> unique = new HashSet<string>(StringComparer.Ordinal);
            List<KeyInfo> values = new List<KeyInfo>();
            foreach (KeyInfo info in source)
            {
                if (config != null && info.Config != config)
                {
                    continue;
                }
                counts.TryGetValue(info.Key, out int count);
                counts[info.Key] = count + 1;
                if (requiredType.HasValue && info.Type != requiredType.Value)
                {
                    continue;
                }
                if (unique.Add($"{info.Key}\n{info.Type}"))
                {
                    values.Add(info);
                }
            }

            var labels = new string[values.Count + 1];
            var keys = new string[values.Count + 1];
            var types = new RemoteConfigValueType[values.Count + 1];
            var typeLabels = new string[values.Count + 1];
            var details = new string[values.Count + 1];
            var matchCounts = new int[values.Count + 1];
            labels[0] = "None";
            keys[0] = string.Empty;
            typeLabels[0] = string.Empty;
            details[0] = "Clear the optional Remote Config key.";
            matchCounts[0] = 1;
            int optionIndex = 1;
            for (int index = 0; index < values.Count; index++)
            {
                KeyInfo info = values[index];
                int matchCount = counts[info.Key];
                string typeLabel = info.Type.ToString();

                labels[optionIndex] = info.Key;
                keys[optionIndex] = info.Key;
                types[optionIndex] = info.Type;
                typeLabels[optionIndex] = typeLabel;
                matchCounts[optionIndex] = matchCount;
                details[optionIndex] = matchCount > 1
                    ? $"{info.Key} · {typeLabel} · {matchCount} matches; " +
                      "the serialized key is ambiguous."
                    : $"{info.Key} · {typeLabel}";
                optionIndex++;
            }

            return new OptionSet(labels, keys, types, typeLabels, details, matchCounts);
        }

        private readonly struct KeyInfo
        {
            public string Key { get; }
            public RemoteConfigValueType Type { get; }
            public RemoteConfigConfig Config { get; }

            public KeyInfo(string key, RemoteConfigValueType type, RemoteConfigConfig config)
            {
                Key = key;
                Type = type;
                Config = config;
            }
        }

        internal sealed class OptionSet
        {
            public static readonly OptionSet Empty =
                new OptionSet(
                    new[] { "None" },
                    new[] { string.Empty },
                    new RemoteConfigValueType[1],
                    new[] { string.Empty },
                    new[] { "Clear the optional Remote Config key." },
                    new[] { 1 });
            public static readonly OptionSet Loading =
                new OptionSet(
                    new[] { "Loading…" },
                    new[] { string.Empty },
                    new RemoteConfigValueType[1],
                    new[] { string.Empty },
                    new[] { "Remote Config keys are loading." },
                    new[] { 0 });

            private readonly Dictionary<string, int> _indices;
            private readonly Dictionary<string, int> _matchCountsByKey;

            public string[] Labels { get; }
            public string[] Keys { get; }
            public RemoteConfigValueType[] Types { get; }
            public string[] TypeLabels { get; }
            public string[] Details { get; }
            public int[] MatchCounts { get; }

            public OptionSet(
                string[] labels,
                string[] keys,
                RemoteConfigValueType[] types,
                string[] typeLabels,
                string[] details,
                int[] matchCounts)
            {
                Labels = labels;
                Keys = keys;
                Types = types;
                TypeLabels = typeLabels;
                Details = details;
                MatchCounts = matchCounts;
                _indices = new Dictionary<string, int>(keys.Length, StringComparer.Ordinal);
                _matchCountsByKey = new Dictionary<string, int>(keys.Length, StringComparer.Ordinal);
                for (int index = 0; index < keys.Length; index++)
                {
                    if (!_indices.ContainsKey(keys[index]))
                    {
                        _indices.Add(keys[index], index);
                    }

                    if (!_matchCountsByKey.TryGetValue(
                            keys[index],
                            out int currentCount) ||
                        matchCounts[index] > currentCount)
                    {
                        _matchCountsByKey[keys[index]] = matchCounts[index];
                    }
                }
            }

            public int GetMatchCount(string key)
            {
                return _matchCountsByKey.TryGetValue(key ?? string.Empty, out int count)
                    ? count
                    : 0;
            }

            public int GetIndex(string key)
            {
                return _indices.TryGetValue(key ?? string.Empty, out int index)
                    ? index
                    : -1;
            }

        }
    }
}
