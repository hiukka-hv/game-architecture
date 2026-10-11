using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;
using UnityArchitect.Systems.RemoteConfig;

[assembly: InternalsVisibleTo("UnityArchitect.RemoteConfig.Tests")]

namespace UnityArchitect.Platforms.Unity.RemoteConfig.Editor
{
    [CustomPropertyDrawer(typeof(RemoteConfigKeyAttribute))]
    internal sealed class RemoteConfigKeyDrawer : PropertyDrawer
    {
        private static readonly GUIContent SchemaErrorContent = new GUIContent(
            "RemoteConfigKey supports string fields only.");
        private RemoteConfigConfig _configuration;
        private readonly GUIContent _selectorContent = new GUIContent();
        private string _cachedMissingKey;
        private string _cachedMissingTooltip;
        private RemoteConfigValueType? _cachedRequiredType;
        private string _cachedEmptyTooltip;

        public override void OnGUI(
            Rect position,
            SerializedProperty property,
            GUIContent label)
        {
            if (property.propertyType != SerializedPropertyType.String)
            {
                EditorGUI.BeginProperty(position, label, property);
                EditorGUI.HelpBox(
                    EditorGUI.IndentedRect(position),
                    SchemaErrorContent.text,
                    MessageType.Error);
                EditorGUI.EndProperty();
                return;
            }

            EditorGUI.BeginProperty(position, label, property);
            Rect configRect = new Rect(position.x, position.y, position.width, EditorGUIUtility.singleLineHeight);
            using (EditorUiProperty.AuthoringBusyScope())
            {
                _configuration = (RemoteConfigConfig)EditorGUI.ObjectField(configRect,
                    new GUIContent("Config Context", "Editor-only context; does not assign runtime composition."),
                    _configuration, typeof(RemoteConfigConfig), false);
            }
            float contextHeight = EditorGUIUtility.singleLineHeight + EditorGUIUtility.standardVerticalSpacing;
            position.y += contextHeight;
            position.height -= contextHeight;
            using (var contentScope =
                   new EditorUiProperty.ContentScope(position))
            {
            RemoteConfigKeyAttribute keyAttribute =
                (RemoteConfigKeyAttribute)attribute;
            bool ready = RemoteConfigKeyCache.TryGetScopedOptionSet(
                _configuration, keyAttribute.RequiredType,
                out RemoteConfigKeyCache.OptionSet options);
            bool mixed = property.hasMultipleDifferentValues;
            string current = mixed
                ? string.Empty
                : property.stringValue ?? string.Empty;
            int selectedIndex = ready
                ? options.GetIndex(current)
                : -1;
            int matchCount = ready
                ? options.GetMatchCount(current)
                : 0;
            bool missing = _configuration != null && ready && current.Length > 0 && matchCount == 0;
            bool ambiguous = ready && current.Length > 0 && matchCount > 1;
            EditorUiProperty.SelectorState state = mixed
                ? EditorUiProperty.SelectorState.Mixed
                : !ready
                    ? EditorUiProperty.SelectorState.Loading
                    : current.Length == 0
                        ? EditorUiProperty.SelectorState.Empty
                        : missing
                            ? EditorUiProperty.SelectorState.Missing
                            : ambiguous
                                ? EditorUiProperty.SelectorState.Ambiguous
                            : EditorUiProperty.SelectorState.Normal;
            string tooltip = missing
                ? GetMissingTooltip(current)
                : current.Length > 0 && selectedIndex >= 0
                    ? options.Details[selectedIndex]
                    : GetEmptyTooltip(keyAttribute.RequiredType);
            EditorUiProperty.UpdateSelectorContent(
                _selectorContent,
                current,
                "None",
                state,
                tooltip);
            EditorUiProperty.Layout layout =
                EditorUiProperty.CalculateLayout(
                    contentScope.Position,
                    EditorGUIUtility.singleLineHeight,
                    EditorUiProperty.GetLabelWidth(label),
                    false,
                    0f);
            if (layout.Label.width > 0f)
            {
                EditorGUI.LabelField(layout.Label, label);
            }
            bool isBusy = EditorApplication.isCompiling ||
                          EditorApplication.isUpdating;
            using (EditorUiProperty.AuthoringBusyScope(isBusy))
            {
                if (EditorUiProperty.DrawSelector(
                        layout.Control,
                        _selectorContent,
                        state,
                        ready && _configuration != null))
                {
                    UnityEngine.Object[] targets =
                        property.serializedObject.targetObjects;
                    string propertyPath = property.propertyPath;
                    property.serializedObject.ApplyModifiedProperties();
                    RemoteConfigConfig configuration = _configuration;
                    EditorUiSelectionSnapshot targetSnapshot = new EditorUiSelectionSnapshot(targets);
                    EditorUiSelectionSnapshot configSnapshot = new EditorUiSelectionSnapshot(configuration);
                    PopupWindow.Show(
                        layout.Control,
                        new RemoteConfigKeyPicker(
                            options,
                            current,
                            selected =>
                                _configuration == configuration && ApplySelection(
                                    targets, propertyPath, selected, configuration, keyAttribute.RequiredType,
                                    targetSnapshot, configSnapshot)));
                }
            }
            }
            EditorGUI.EndProperty();
        }

        public override float GetPropertyHeight(
            SerializedProperty property,
            GUIContent label)
        {
            if (property.propertyType != SerializedPropertyType.String)
            {
                return EditorUiProperty.GetHelpBoxHeight(
                    SchemaErrorContent,
                    EditorUiProperty.GetCurrentContentWidth());
            }

            return EditorGUIUtility.singleLineHeight + EditorGUIUtility.standardVerticalSpacing +
                EditorUiProperty.GetHeight(
                EditorUiProperty.GetCurrentContentWidth(),
                EditorGUIUtility.singleLineHeight,
                EditorUiProperty.GetLabelWidth(label),
                false,
                0f);
        }

        internal static bool ApplySelection(
            UnityEngine.Object[] targets, string path, string key, RemoteConfigConfig config,
            RemoteConfigValueType? requiredType, EditorUiSelectionSnapshot targetSnapshot,
            EditorUiSelectionSnapshot configSnapshot)
        {
            if (!targetSnapshot.IsCurrent() || !configSnapshot.IsCurrent())
            {
                return false;
            }

            RemoteConfigKeyCache.OptionSet current = RemoteConfigKeyCache.GetFreshOptions(config, requiredType);
            if (!string.IsNullOrEmpty(key) && current.GetMatchCount(key) != 1)
            {
                return false;
            }

            EditorUiProperty.ApplyStringToTargets(targets, path, key, "Select Remote Config Key");
            return true;
        }

        private string GetMissingTooltip(string key)
        {
            if (string.Equals(
                    _cachedMissingKey,
                    key,
                    StringComparison.Ordinal))
            {
                return _cachedMissingTooltip;
            }

            _cachedMissingKey = key;
            _cachedMissingTooltip =
                $"Remote Config key '{key}' was not found.";
            return _cachedMissingTooltip;
        }

        private string GetEmptyTooltip(RemoteConfigValueType? requiredType)
        {
            if (_cachedRequiredType == requiredType &&
                !string.IsNullOrEmpty(_cachedEmptyTooltip))
            {
                return _cachedEmptyTooltip;
            }

            _cachedRequiredType = requiredType;
            _cachedEmptyTooltip = requiredType.HasValue
                ? $"Select a {requiredType.Value} key."
                : "Select a Remote Config key.";
            return _cachedEmptyTooltip;
        }

        private sealed class RemoteConfigKeyPicker : PopupWindowContent
        {
            private sealed class Option
            {
                public string Key;
                public string TypeLabel;
                public GUIContent Primary;
                public GUIContent Secondary;
                public GUIContent Badge;
                public bool IsSelectable;
            }

            private readonly Option[] _options;
            private readonly string _current;
            private readonly Func<string, bool> _onSelected;
            private readonly EditorUiList.SearchFilter<Option> _filter;
            private string _search = string.Empty;
            private string _error;
            private Vector2 _scroll;

            public RemoteConfigKeyPicker(
                RemoteConfigKeyCache.OptionSet optionSet,
                string current,
                Func<string, bool> onSelected)
            {
                _current = current ?? string.Empty;
                _onSelected = onSelected ??
                    throw new ArgumentNullException(nameof(onSelected));
                int optionCount = 0;
                for (int index = 0; index < optionSet.Keys.Length; index++)
                {
                    if (!string.IsNullOrEmpty(optionSet.Keys[index]))
                    {
                        optionCount++;
                    }
                }

                _options = new Option[optionCount];
                int optionIndex = 0;
                for (int index = 0; index < optionSet.Keys.Length; index++)
                {
                    string key = optionSet.Keys[index] ?? string.Empty;
                    if (key.Length == 0)
                    {
                        continue;
                    }

                    int matchCount = optionSet.MatchCounts[index];
                    string detail = optionSet.Details[index];
                    string typeLabel = optionSet.TypeLabels[index];
                    _options[optionIndex] = new Option
                    {
                        Key = key,
                        TypeLabel = typeLabel,
                        Primary = new GUIContent(key, detail),
                        Secondary = new GUIContent(typeLabel, detail),
                        Badge = matchCount > 1
                            ? new GUIContent("Duplicate", detail)
                            : null,
                        IsSelectable = matchCount == 1
                    };
                    optionIndex++;
                }

                _filter = new EditorUiList.SearchFilter<Option>(Matches);
            }

            public override Vector2 GetWindowSize()
            {
                return new Vector2(380f, 420f);
            }

            public override void OnGUI(Rect rect)
            {
                Event currentEvent = Event.current;
                if (currentEvent.type == EventType.KeyDown &&
                    currentEvent.keyCode == KeyCode.Escape)
                {
                    editorWindow.Close();
                    currentEvent.Use();
                    return;
                }

                if (!string.IsNullOrEmpty(_error))
                {
                    EditorGUILayout.HelpBox(_error, MessageType.Warning);
                }
                EditorGUILayout.Space(EditorUiMetrics.InnerSpacing);
                EditorUiLayout.DrawSectionHeader(
                    "Remote Config Key",
                    "The field stores only the stable logical key.");
                using (EditorUiProperty.AuthoringBusyScope())
                {
                    _search = EditorGUILayout.TextField(
                        _search,
                        EditorStyles.toolbarSearchField);
                    _scroll = EditorGUILayout.BeginScrollView(_scroll);
                    if (EditorUiList.SelectableRow(
                            EditorGUIUtility.TrTextContent("None"),
                            null,
                            null,
                            _current.Length == 0))
                    {
                        Select(string.Empty);
                    }

                    IReadOnlyList<int> visible =
                        _filter.GetVisibleIndices(_options, _search);
                    for (int index = 0; index < visible.Count; index++)
                    {
                        Option option = _options[visible[index]];
                        if (EditorUiList.SelectableRow(
                                option.Primary,
                                option.Secondary,
                                option.Badge,
                                string.Equals(
                                    option.Key,
                                    _current,
                                    StringComparison.Ordinal),
                                option.IsSelectable))
                        {
                            Select(option.Key);
                        }
                    }

                    if (visible.Count == 0)
                    {
                        EditorGUILayout.HelpBox(
                            "No Remote Config key matches this search.",
                            MessageType.Info);
                    }
                    EditorGUILayout.EndScrollView();
                }
            }

            private void Select(string selected)
            {
                if (IsAuthoringBusy())
                {
                    return;
                }

                if (!_onSelected(selected))
                {
                    _error = "Config, key or target changed. Reopen the picker.";
                    return;
                }
                editorWindow.Close();
                GUIUtility.ExitGUI();
            }

            private static bool IsAuthoringBusy() =>
                EditorApplication.isPlayingOrWillChangePlaymode ||
                EditorApplication.isCompiling ||
                EditorApplication.isUpdating;

            private static bool Matches(Option option, string query)
            {
                return option.Key.IndexOf(
                           query,
                           StringComparison.OrdinalIgnoreCase) >= 0 ||
                       option.TypeLabel.IndexOf(
                           query,
                           StringComparison.OrdinalIgnoreCase) >= 0;
            }
        }
    }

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

        public static bool TryGetOptionSet(
            RemoteConfigValueType? requiredType,
            out OptionSet options)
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

            string[] guids = AssetDatabase.FindAssets(
                "t:RemoteConfigConfig");
            Array.Sort(guids, StringComparer.Ordinal);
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
            InternalEditorUtility.RepaintAllViews();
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

            return new OptionSet(
                labels,
                keys,
                types,
                typeLabels,
                details,
                matchCounts);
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
                _indices = new Dictionary<string, int>(
                    keys.Length,
                    StringComparer.Ordinal);
                _matchCountsByKey = new Dictionary<string, int>(
                    keys.Length,
                    StringComparer.Ordinal);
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
                return _matchCountsByKey.TryGetValue(
                    key ?? string.Empty,
                    out int count)
                    ? count
                    : 0;
            }

            public int GetIndex(string key)
            {
                return _indices.TryGetValue(
                    key ?? string.Empty,
                    out int index)
                    ? index
                    : -1;
            }

        }
    }
}
