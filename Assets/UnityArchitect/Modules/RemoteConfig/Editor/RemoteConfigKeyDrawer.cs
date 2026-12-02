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

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            if (property.propertyType != SerializedPropertyType.String)
            {
                EditorGUI.BeginProperty(position, label, property);
                EditorGUI.HelpBox(EditorGUI.IndentedRect(position), SchemaErrorContent.text, MessageType.Error);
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
            EditorUiProperty.UpdateSelectorContent(_selectorContent, current, "None", state, tooltip);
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

        public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
        {
            if (property.propertyType != SerializedPropertyType.String)
            {
                return EditorUiProperty.GetHelpBoxHeight(SchemaErrorContent, EditorUiProperty.GetCurrentContentWidth());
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
            if (string.Equals(_cachedMissingKey, key, StringComparison.Ordinal))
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

        private sealed class RemoteConfigKeyPicker : EditorUiSearchPopup<RemoteConfigKeyPicker.Option>
        {
            internal sealed class Option
            {
                public string Key;
                public string TypeLabel;
                public GUIContent Primary;
                public GUIContent Secondary;
                public GUIContent Badge;
                public bool IsSelectable;
            }

            private readonly string _current;
            private readonly Func<string, bool> _onSelected;

            public RemoteConfigKeyPicker(
                RemoteConfigKeyCache.OptionSet optionSet,
                string current,
                Func<string, bool> onSelected)
                : base(BuildOptions(optionSet), Matches)
            {
                _current = current ?? string.Empty;
                _onSelected = onSelected ??
                    throw new ArgumentNullException(nameof(onSelected));
            }

            private static Option[] BuildOptions(RemoteConfigKeyCache.OptionSet optionSet)
            {
                int optionCount = 0;
                for (int index = 0; index < optionSet.Keys.Length; index++)
                {
                    if (!string.IsNullOrEmpty(optionSet.Keys[index]))
                    {
                        optionCount++;
                    }
                }

                var options = new Option[optionCount];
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
                    options[optionIndex] = new Option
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

                return options;
            }

            protected override string Title => "Remote Config Key";

            protected override string Hint => "The field stores only the stable logical key.";

            protected override string EmptyMessage => "No Remote Config key matches this search.";

            protected override Vector2 WindowSize => new Vector2(380f, 420f);

            protected override void DrawHeader()
            {
                EditorGUILayout.Space(EditorUiMetrics.InnerSpacing);
                EditorUiLayout.DrawSectionHeader(Title, Hint);
            }

            protected override void DrawLeadingRows()
            {
                if (EditorUiList.SelectableRow(
                        EditorGUIUtility.TrTextContent("None"),
                        null,
                        null,
                        _current.Length == 0))
                {
                    Select(string.Empty);
                }
            }

            protected override void DrawOption(int index, Option option)
            {
                if (EditorUiList.SelectableRow(
                        option.Primary,
                        option.Secondary,
                        option.Badge,
                        string.Equals(option.Key, _current, StringComparison.Ordinal),
                        option.IsSelectable))
                {
                    Select(option.Key);
                }
            }

            private void Select(string selected)
            {
                SelectAndClose(() =>
                {
                    if (_onSelected(selected))
                    {
                        return true;
                    }

                    Error = "Config, key or target changed. Reopen the picker.";
                    return false;
                });
            }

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
}
