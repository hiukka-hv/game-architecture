using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;

namespace UnityArchitect.Platforms.Unity.Advertising.Editor
{
    [CustomPropertyDrawer(typeof(AdvertisingPlacementIdAttribute))]
    public sealed class AdvertisingPlacementIdPropertyDrawer : PropertyDrawer
    {
        private static readonly GUIContent SchemaErrorContent = new GUIContent(
            "AdvertisingPlacementId can only be used on a string field.");

        private AdvertisingConfiguration _configuration;
        private AdvertisingCatalogEditorUtility.PlacementOption[] _filterSource;
        private AdvertisingCatalogEditorUtility.PlacementOption[] _filteredOptions;
        private readonly GUIContent _selectorContent = new GUIContent();
        private readonly GUIContent _warningContent = new GUIContent();
        private AdvertisingCatalogEditorUtility.PlacementOption[]
            _resolvedOptions;
        private string _resolvedPlacementId = string.Empty;
        private int _resolvedIndex = -1;
        private int _resolvedMatchCount;
        private string _warningPlacementId = string.Empty;
        private int _warningKind;
        private int _warningMatchCount;
        private string _warningMessage = string.Empty;

        public override void OnGUI(
            Rect position,
            SerializedProperty property,
            GUIContent label)
        {
            EditorGUI.BeginProperty(position, label, property);
            var contentScope = new EditorUiProperty.ContentScope(position);
            try
            {
                Rect contentPosition = contentScope.Position;
                if (property.propertyType != SerializedPropertyType.String)
                {
                    EditorGUI.HelpBox(
                        contentPosition,
                        SchemaErrorContent.text,
                        MessageType.Error);
                    return;
                }

                bool cacheReady = TryGetPlacementOptions(
                    out AdvertisingCatalogEditorUtility.PlacementOption[]
                        options);
                bool hasMixedValues = property.hasMultipleDifferentValues;
                string currentId = hasMixedValues
                    ? string.Empty
                    : property.stringValue;
                ResolveCurrentOption(options, currentId);
                bool missing = _configuration != null && cacheReady &&
                               !hasMixedValues &&
                               !string.IsNullOrEmpty(currentId) &&
                               _resolvedMatchCount == 0;
                bool ambiguous = cacheReady &&
                                 !hasMixedValues &&
                                 _resolvedMatchCount > 1;
                string warningMessage = GetWarningMessage(
                    currentId,
                    missing,
                    ambiguous,
                    _resolvedMatchCount);
                float messageHeight = GetMessageHeight(
                    warningMessage,
                    contentPosition.width);
                EditorUiProperty.Layout layout =
                    EditorUiProperty.CalculateLayout(
                        contentPosition,
                        EditorGUIUtility.singleLineHeight,
                        EditorUiProperty.GetLabelWidth(label),
                        false,
                        0f,
                        messageHeight);
                if (layout.Label.width > 0f)
                {
                    EditorGUI.LabelField(layout.Label, label);
                }

                EditorUiProperty.SelectorState state = _configuration == null && !hasMixedValues
                    ? EditorUiProperty.SelectorState.Normal : ResolveState(
                    hasMixedValues,
                    cacheReady,
                    currentId,
                    _resolvedMatchCount);
                EditorUiProperty.UpdateSelectorContent(
                    _selectorContent,
                    currentId,
                    "Select Placement…",
                    state,
                    GetTooltip(
                        options,
                        currentId,
                        cacheReady,
                        warningMessage));

                using (EditorUiProperty.AuthoringBusyScope())
                {
                    if (EditorUiProperty.DrawSelector(
                            layout.Control,
                            _selectorContent,
                            state,
                            cacheReady))
                    {
                        property.serializedObject.ApplyModifiedProperties();
                        PopupWindow.Show(
                            layout.Control,
                            new AdvertisingPlacementPicker(
                                options,
                                currentId,
                                property.serializedObject.targetObjects,
                                property.propertyPath,
                                this));
                    }
                }

                if (!string.IsNullOrEmpty(warningMessage))
                {
                    EditorGUI.HelpBox(
                        layout.Message,
                        warningMessage,
                        MessageType.Warning);
                }
            }
            finally
            {
                contentScope.Dispose();
                EditorGUI.EndProperty();
            }
        }

        public override float GetPropertyHeight(
            SerializedProperty property,
            GUIContent label)
        {
            float availableWidth =
                EditorUiProperty.GetCurrentContentWidth();
            if (property.propertyType != SerializedPropertyType.String)
            {
                return EditorUiProperty.GetHelpBoxHeight(
                    SchemaErrorContent,
                    availableWidth);
            }

            bool cacheReady = TryGetPlacementOptions(
                out AdvertisingCatalogEditorUtility.PlacementOption[]
                    options);
            bool hasMixedValues = property.hasMultipleDifferentValues;
            string currentId = hasMixedValues
                ? string.Empty
                : property.stringValue;
            ResolveCurrentOption(options, currentId);
            bool missing = _configuration != null && cacheReady &&
                           !hasMixedValues &&
                           !string.IsNullOrEmpty(currentId) &&
                           _resolvedMatchCount == 0;
            bool ambiguous = cacheReady &&
                             !hasMixedValues &&
                             _resolvedMatchCount > 1;
            string warningMessage = GetWarningMessage(
                currentId,
                missing,
                ambiguous,
                _resolvedMatchCount);

            return EditorUiProperty.GetHeight(
                availableWidth,
                EditorGUIUtility.singleLineHeight,
                EditorUiProperty.GetLabelWidth(label),
                false,
                0f,
                GetMessageHeight(warningMessage, availableWidth));
        }

        private bool TryGetPlacementOptions(
            out AdvertisingCatalogEditorUtility.PlacementOption[] options)
        {
            bool ready = AdvertisingCatalogEditorUtility.TryGetCachedPlacementOptions(out var source);
            AdvertisingCatalogEditorUtility.PlacementOption[] scoped = ready
                ? AdvertisingCatalogEditorUtility.ScopeOptions(_configuration?.Catalog, source)
                : Array.Empty<AdvertisingCatalogEditorUtility.PlacementOption>();
            if (!ReferenceEquals(scoped, _filterSource))
            {
                _filterSource = scoped;
                _filteredOptions = FilterOptions(scoped, (AdvertisingPlacementIdAttribute)attribute);
            }

            options = _filteredOptions;
            return ready;
        }

        private static AdvertisingCatalogEditorUtility.PlacementOption[] FilterOptions(
            AdvertisingCatalogEditorUtility.PlacementOption[] source,
            AdvertisingPlacementIdAttribute filter)
        {
            if (!filter.HasBehaviorFilter)
            {
                return source;
            }

            List<AdvertisingCatalogEditorUtility.PlacementOption> selected =
                new List<AdvertisingCatalogEditorUtility.PlacementOption>();
            foreach (AdvertisingCatalogEditorUtility.PlacementOption option in source)
            {
                if (option.Behavior == filter.Behavior &&
                    (!filter.HasFormatFilter || option.FormatKey == filter.FormatKey))
                {
                    selected.Add(option);
                }
            }

            return selected.ToArray();
        }

        private void ResolveCurrentOption(
            AdvertisingCatalogEditorUtility.PlacementOption[] options,
            string placementId)
        {
            string resolvedId = placementId ?? string.Empty;
            if (ReferenceEquals(_resolvedOptions, options) &&
                string.Equals(
                    _resolvedPlacementId,
                    resolvedId,
                    StringComparison.Ordinal))
            {
                return;
            }

            _resolvedOptions = options;
            _resolvedPlacementId = resolvedId;
            _resolvedIndex = -1;
            _resolvedMatchCount = 0;
            for (int index = 0; index < options.Length; index++)
            {
                if (!string.Equals(
                        options[index].Id,
                        resolvedId,
                        StringComparison.Ordinal))
                {
                    continue;
                }

                _resolvedIndex = index;
                _resolvedMatchCount = options[index].MatchCount;
                break;
            }
        }

        private string CreateMissingMessage(string placementId)
        {
            var placementAttribute =
                (AdvertisingPlacementIdAttribute)attribute;
            string problem = placementAttribute.HasFormatFilter
                ? $"Advertising placement '{placementId}' is missing or " +
                  $"does not use format '{placementAttribute.FormatKey}'."
                : placementAttribute.HasBehaviorFilter
                    ? $"Advertising placement '{placementId}' is missing " +
                      "or does not use " +
                      $"{placementAttribute.Behavior} behavior."
                    : $"Advertising placement '{placementId}' is not " +
                      "present in an Advertising Catalog.";
            return problem +
                   " Add or repair it in Advertising Manager, or choose " +
                   "another placement.";
        }

        private string GetWarningMessage(
            string placementId,
            bool missing,
            bool ambiguous,
            int matchCount)
        {
            if (_configuration == null)
            {
                return "Choose Configuration in the picker to validate this ID against its catalog. " +
                    "Authoring context does not assign runtime configuration.";
            }

            int kind = missing ? 1 : ambiguous ? 2 : 0;
            if (kind == 0)
            {
                return string.Empty;
            }

            string resolved = placementId ?? string.Empty;
            if (_warningKind == kind &&
                _warningMatchCount == matchCount &&
                string.Equals(
                    _warningPlacementId,
                    resolved,
                    StringComparison.Ordinal))
            {
                return _warningMessage;
            }

            _warningKind = kind;
            _warningMatchCount = matchCount;
            _warningPlacementId = resolved;
            _warningMessage = missing
                ? CreateMissingMessage(resolved)
                : $"Advertising placement '{resolved}' matches " +
                  $"{matchCount} eligible catalog entries. Keep one " +
                  "placement owner before using this ID.";
            return _warningMessage;
        }

        private float GetMessageHeight(string message, float width)
        {
            if (string.IsNullOrEmpty(message))
            {
                return 0f;
            }

            _warningContent.text = message;
            return EditorUiProperty.GetHelpBoxHeight(
                _warningContent,
                width);
        }

        private string GetTooltip(
            AdvertisingCatalogEditorUtility.PlacementOption[] options,
            string currentId,
            bool cacheReady,
            string warningMessage)
        {
            if (!cacheReady)
            {
                return "Advertising placements are refreshing.";
            }

            if (!string.IsNullOrEmpty(warningMessage))
            {
                return warningMessage;
            }

            return _resolvedIndex >= 0 &&
                   ReferenceEquals(_resolvedOptions, options)
                ? options[_resolvedIndex].Tooltip
                : currentId;
        }

        internal static bool ApplySelection(
            UnityEngine.Object[] targets,
            string propertyPath,
            string placementId,
            AdvertisingConfiguration configuration,
            EditorUiSelectionSnapshot targetsSnapshot,
            EditorUiSelectionSnapshot contextSnapshot,
            AdvertisingPlacementIdAttribute filter)
        {
            if (!targetsSnapshot.IsCurrent() || configuration == null ||
                contextSnapshot == null || !contextSnapshot.IsCurrent() || configuration.Catalog == null)
            {
                return false;
            }

            AdvertisingCatalogEditorUtility.Invalidate();
            AdvertisingCatalogEditorUtility.PlacementOption[] options = FilterOptions(
                AdvertisingCatalogEditorUtility.GetCatalogOptions(configuration.Catalog), filter);
            bool valid = string.IsNullOrEmpty(placementId);
            foreach (AdvertisingCatalogEditorUtility.PlacementOption option in options)
            {
                if (option.Id == placementId && option.MatchCount == 1)
                {
                    valid = true;
                }
            }

            if (!valid)
            {
                return false;
            }

            EditorUiProperty.ApplyStringToTargets(
                targets, propertyPath, placementId, "Select Advertising Placement");
            return true;
        }

        private static EditorUiProperty.SelectorState ResolveState(
            bool hasMixedValues,
            bool cacheReady,
            string currentId,
            int matchCount)
        {
            if (hasMixedValues)
            {
                return EditorUiProperty.SelectorState.Mixed;
            }

            if (!cacheReady)
            {
                return EditorUiProperty.SelectorState.Loading;
            }

            if (string.IsNullOrEmpty(currentId))
            {
                return EditorUiProperty.SelectorState.Empty;
            }

            if (matchCount == 0)
            {
                return EditorUiProperty.SelectorState.Missing;
            }

            return matchCount > 1
                ? EditorUiProperty.SelectorState.Ambiguous
                : EditorUiProperty.SelectorState.Normal;
        }

        private sealed class AdvertisingPlacementPicker : PopupWindowContent
        {
            private const string SearchControlName =
                "AdvertisingPlacementSearch";
            private static readonly GUIContent NoneContent = new GUIContent(
                "None",
                "Clear the Advertising Placement ID.");

            private AdvertisingCatalogEditorUtility.PlacementOption[]
                _options;
            private readonly AdvertisingPlacementIdPropertyDrawer _owner;
            private readonly EditorUiSelectionSnapshot _targetsSnapshot;
            private EditorUiSelectionSnapshot _contextSnapshot;
            private AdvertisingConfiguration _configuration;
            private string _status;
            private readonly string _currentId;
            private readonly UnityEngine.Object[] _targets;
            private readonly string _propertyPath;
            private readonly EditorUiList.SearchFilter<
                AdvertisingCatalogEditorUtility.PlacementOption> _filter =
                    new EditorUiList.SearchFilter<
                        AdvertisingCatalogEditorUtility.PlacementOption>(
                            MatchesSearch);
            private readonly GUIContent _primaryContent = new GUIContent();
            private readonly GUIContent _secondaryContent = new GUIContent();
            private readonly GUIContent _badgeContent = new GUIContent();
            private string _search = string.Empty;
            private Vector2 _scroll;
            private bool _didFocusSearch;

            public AdvertisingPlacementPicker(
                AdvertisingCatalogEditorUtility.PlacementOption[] options,
                string currentId,
                UnityEngine.Object[] targets,
                string propertyPath,
                AdvertisingPlacementIdPropertyDrawer owner)
            {
                _options = options ?? Array.Empty<
                    AdvertisingCatalogEditorUtility.PlacementOption>();
                _currentId = currentId ?? string.Empty;
                _targets = targets ?? Array.Empty<UnityEngine.Object>();
                _propertyPath = propertyPath ?? string.Empty;
                _owner = owner;
                _targetsSnapshot = new EditorUiSelectionSnapshot(_targets);
                SetConfiguration(owner._configuration);
            }

            private void SetConfiguration(AdvertisingConfiguration configuration)
            {
                _configuration = configuration;
                _owner._configuration = configuration;
                _contextSnapshot = configuration != null && configuration.Catalog != null
                    ? new EditorUiSelectionSnapshot(configuration, configuration.Catalog) : null;
                AdvertisingCatalogEditorUtility.Invalidate();
                _options = _contextSnapshot == null ? Array.Empty<AdvertisingCatalogEditorUtility.PlacementOption>() :
                    FilterOptions(AdvertisingCatalogEditorUtility.GetCatalogOptions(configuration.Catalog),
                        (AdvertisingPlacementIdAttribute)_owner.attribute);
                _filter.Invalidate();
                _status = null;
            }

            public override Vector2 GetWindowSize()
            {
                return new Vector2(480f, 440f);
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

                if (!_didFocusSearch &&
                    currentEvent.rawType == EventType.MouseDown)
                {
                    _didFocusSearch = true;
                }

                EditorGUILayout.Space(5f);
                EditorGUILayout.LabelField(
                    "Advertising Placement",
                    EditorStyles.boldLabel);
                EditorGUILayout.LabelField(
                    "Search by stable ID, format, behavior, provider, or " +
                    "catalog.",
                    EditorStyles.miniLabel);

                using (EditorUiProperty.AuthoringBusyScope())
                {
                    AdvertisingConfiguration selected = (AdvertisingConfiguration)EditorGUILayout.ObjectField(
                        "Configuration", _configuration, typeof(AdvertisingConfiguration), false);
                    if (selected != _configuration)
                    {
                        SetConfiguration(selected);
                    }
                }

                if (_contextSnapshot == null)
                {
                    EditorGUILayout.HelpBox("Select a Configuration with a catalog. " +
                        "This only sets the picker context.", MessageType.Info);
                }
                if (!string.IsNullOrEmpty(_status))
                {
                    EditorGUILayout.HelpBox(_status, MessageType.Warning);
                }

                GUI.SetNextControlName(SearchControlName);
                string nextSearch = EditorGUILayout.TextField(
                    _search,
                    EditorStyles.toolbarSearchField);
                if (!string.Equals(
                        nextSearch,
                        _search,
                        StringComparison.Ordinal))
                {
                    _search = nextSearch;
                    _filter.Invalidate();
                }

                if (!_didFocusSearch &&
                    currentEvent.type == EventType.Repaint)
                {
                    EditorGUI.FocusTextInControl(SearchControlName);
                    _didFocusSearch = true;
                    editorWindow?.Repaint();
                }

                EditorGUILayout.Space(3f);
                _scroll = EditorGUILayout.BeginScrollView(_scroll);
                using (EditorUiProperty.AuthoringBusyScope())
                {
                    DrawNoneOption();
                    IReadOnlyList<int> visibleIndices =
                        _filter.GetVisibleIndices(_options, _search);
                    for (int index = 0;
                         index < visibleIndices.Count;
                         index++)
                    {
                        DrawOption(_options[visibleIndices[index]]);
                    }

                    if (visibleIndices.Count == 0)
                    {
                        EditorGUILayout.HelpBox(
                            string.IsNullOrWhiteSpace(_search)
                                ? "No compatible Advertising placements " +
                                  "are available."
                                : "No placement matches this search.",
                            MessageType.Info);
                    }
                }

                EditorGUILayout.EndScrollView();
            }

            private void DrawNoneOption()
            {
                bool selected = string.IsNullOrEmpty(_currentId);
                if (EditorUiList.SelectableRow(
                        NoneContent,
                        null,
                        null,
                        selected))
                {
                    Select(string.Empty);
                }
            }

            private void DrawOption(
                AdvertisingCatalogEditorUtility.PlacementOption option)
            {
                EditorUiProperty.UpdateContent(
                    _primaryContent,
                    option.Id,
                    option.Tooltip);
                EditorUiProperty.UpdateContent(
                    _secondaryContent,
                    option.Detail,
                    option.Tooltip);
                GUIContent badge = null;
                if (option.MatchCount > 1)
                {
                    badge = EditorUiProperty.UpdateContent(
                        _badgeContent,
                        "Duplicate",
                        "This stable placement ID has more than one owner.");
                }

                bool selected = string.Equals(
                    option.Id,
                    _currentId,
                    StringComparison.Ordinal);
                if (EditorUiList.SelectableRow(
                        _primaryContent,
                        _secondaryContent,
                        badge,
                        selected,
                        IsOptionSelectable(option.MatchCount)))
                {
                    Select(option.Id);
                }
            }

            private static bool IsOptionSelectable(int matchCount)
            {
                return matchCount == 1;
            }

            private void Select(string placementId)
            {
                if (!ApplySelection(_targets, _propertyPath, placementId, _configuration,
                        _targetsSnapshot, _contextSnapshot, (AdvertisingPlacementIdAttribute)_owner.attribute))
                {
                    _status = "Selection changed or is no longer valid. Close and reopen this picker.";
                    return;
                }
                editorWindow.Close();
                GUIUtility.ExitGUI();
            }

            private static bool MatchesSearch(
                AdvertisingCatalogEditorUtility.PlacementOption option,
                string search)
            {
                return Contains(option.Id, search) ||
                       Contains(option.Label, search) ||
                       Contains(option.Detail, search);
            }

            private static bool Contains(string value, string search)
            {
                return (value?.IndexOf(
                            search,
                            StringComparison.OrdinalIgnoreCase) ?? -1) >= 0;
            }
        }
    }
}
