using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;

namespace UnityArchitect.Platforms.Unity.IAP.Editor
{
    [CustomPropertyDrawer(typeof(IAPProductIdAttribute))]
    public sealed class IAPProductIdPropertyDrawer : PropertyDrawer
    {
        private static readonly GUIContent SchemaErrorContent = new GUIContent(
            "IAPProductId can only be used on a string field.");

        private IAPConfiguration _configuration;
        private readonly GUIContent _selectorContent = new GUIContent();
        private readonly GUIContent _warningContent = new GUIContent();
        private IAPCatalogEditorUtility.ProductOption[] _resolvedOptions;
        private string _resolvedProductId = string.Empty;
        private int _resolvedIndex = -1;
        private int _resolvedMatchCount;
        private string _warningProductId = string.Empty;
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

                bool cacheReady =
                    TryGetProductOptions(
                        out IAPCatalogEditorUtility.ProductOption[] options);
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
                    "Select Product…",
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
                            new IAPProductPicker(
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

            bool cacheReady =
                TryGetProductOptions(
                    out IAPCatalogEditorUtility.ProductOption[] options);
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

        private bool TryGetProductOptions(out IAPCatalogEditorUtility.ProductOption[] options)
        {
            bool ready = IAPCatalogEditorUtility.TryGetCachedProductOptions(out var source);
            options = ready
                ? IAPCatalogEditorUtility.ScopeOptions(_configuration?.Catalog, source)
                : Array.Empty<IAPCatalogEditorUtility.ProductOption>();
            return ready;
        }

        internal static EditorUiProperty.SelectorState ResolveState(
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

        internal static bool IsOptionSelectable(int matchCount)
        {
            return matchCount == 1;
        }

        private void ResolveCurrentOption(
            IAPCatalogEditorUtility.ProductOption[] options,
            string productId)
        {
            string resolvedId = productId ?? string.Empty;
            if (ReferenceEquals(_resolvedOptions, options) &&
                string.Equals(
                    _resolvedProductId,
                    resolvedId,
                    StringComparison.Ordinal))
            {
                return;
            }

            _resolvedOptions = options;
            _resolvedProductId = resolvedId;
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

        private string GetWarningMessage(
            string productId,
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

            string resolved = productId ?? string.Empty;
            if (_warningKind == kind &&
                _warningMatchCount == matchCount &&
                string.Equals(
                    _warningProductId,
                    resolved,
                    StringComparison.Ordinal))
            {
                return _warningMessage;
            }

            _warningKind = kind;
            _warningMatchCount = matchCount;
            _warningProductId = resolved;
            _warningMessage = missing
                ? $"IAP product '{resolved}' is not present in a valid " +
                  "IAP Catalog. Add or repair it in IAP Manager, or choose " +
                  "another product."
                : $"IAP product '{resolved}' is declared in {matchCount} " +
                  "catalog entries. Keep one product owner before using " +
                  "this ID.";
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
            IAPCatalogEditorUtility.ProductOption[] options,
            string currentId,
            bool cacheReady,
            string warningMessage)
        {
            if (!cacheReady)
            {
                return "IAP products are refreshing.";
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
            string productId,
            IAPConfiguration configuration,
            EditorUiSelectionSnapshot targetsSnapshot,
            EditorUiSelectionSnapshot contextSnapshot)
        {
            if (!targetsSnapshot.IsCurrent() || configuration == null ||
                contextSnapshot == null || !contextSnapshot.IsCurrent() || configuration.Catalog == null)
            {
                return false;
            }

            IAPCatalogEditorUtility.Invalidate();
            IAPCatalogEditorUtility.ProductOption[] options = IAPCatalogEditorUtility.GetCatalogOptions(configuration.Catalog);
            bool valid = string.IsNullOrEmpty(productId);
            foreach (IAPCatalogEditorUtility.ProductOption option in options)
            {
                if (option.Id == productId && option.MatchCount == 1)
                {
                    valid = true;
                }
            }

            if (!valid)
            {
                return false;
            }

            EditorUiProperty.ApplyStringToTargets(
                targets, propertyPath, productId, "Select IAP Product");
            return true;
        }

        private sealed class IAPProductPicker : PopupWindowContent
        {
            private static readonly GUIContent NoneContent = new GUIContent(
                "None",
                "Clear the IAP Product ID.");

            private IAPCatalogEditorUtility.ProductOption[] _options;
            private readonly IAPProductIdPropertyDrawer _owner;
            private readonly EditorUiSelectionSnapshot _targetsSnapshot;
            private EditorUiSelectionSnapshot _contextSnapshot;
            private IAPConfiguration _configuration;
            private string _status;
            private readonly string _currentId;
            private readonly UnityEngine.Object[] _targets;
            private readonly string _propertyPath;
            private readonly EditorUiList.SearchFilter<
                IAPCatalogEditorUtility.ProductOption> _filter =
                    new EditorUiList.SearchFilter<
                        IAPCatalogEditorUtility.ProductOption>(MatchesSearch);
            private readonly GUIContent _primaryContent = new GUIContent();
            private readonly GUIContent _secondaryContent = new GUIContent();
            private readonly GUIContent _badgeContent = new GUIContent();
            private string _search = string.Empty;
            private Vector2 _scroll;
            private bool _didFocusSearch;

            public IAPProductPicker(
                IAPCatalogEditorUtility.ProductOption[] options,
                string currentId,
                UnityEngine.Object[] targets,
                string propertyPath,
                IAPProductIdPropertyDrawer owner)
            {
                _options = options ??
                    Array.Empty<IAPCatalogEditorUtility.ProductOption>();
                _currentId = currentId ?? string.Empty;
                _targets = targets ?? Array.Empty<UnityEngine.Object>();
                _propertyPath = propertyPath ?? string.Empty;
                _owner = owner;
                _targetsSnapshot = new EditorUiSelectionSnapshot(_targets);
                SetConfiguration(owner._configuration);
            }

            private void SetConfiguration(IAPConfiguration configuration)
            {
                _configuration = configuration;
                _owner._configuration = configuration;
                _contextSnapshot = configuration != null && configuration.Catalog != null
                    ? new EditorUiSelectionSnapshot(configuration, configuration.Catalog) : null;
                IAPCatalogEditorUtility.Invalidate();
                _options = _contextSnapshot == null ? Array.Empty<IAPCatalogEditorUtility.ProductOption>() :
                    IAPCatalogEditorUtility.GetCatalogOptions(configuration.Catalog);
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
                    "IAP Product",
                    EditorStyles.boldLabel);
                EditorGUILayout.LabelField(
                    "Search by stable ID, title, type, or catalog.",
                    EditorStyles.miniLabel);

                using (EditorUiProperty.AuthoringBusyScope())
                {
                    IAPConfiguration selected = (IAPConfiguration)EditorGUILayout.ObjectField(
                        "Configuration", _configuration, typeof(IAPConfiguration), false);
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

                GUI.SetNextControlName("IAPProductSearch");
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
                    EditorGUI.FocusTextInControl("IAPProductSearch");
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
                                ? "No valid IAP products are available."
                                : "No product matches this search.",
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
                IAPCatalogEditorUtility.ProductOption option)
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
                        "This stable product ID has more than one owner.");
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

            private void Select(string productId)
            {
                if (!ApplySelection(_targets, _propertyPath, productId, _configuration,
                        _targetsSnapshot, _contextSnapshot))
                {
                    _status = "Selection changed or is no longer valid. Close and reopen this picker.";
                    return;
                }
                editorWindow.Close();
                GUIUtility.ExitGUI();
            }

            private static bool MatchesSearch(
                IAPCatalogEditorUtility.ProductOption option,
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
