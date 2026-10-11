using UnityEditor;
using UnityEngine.InputSystem;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;

namespace UnityArchitect.Platforms.Unity.Input.Editor
{
    [CustomPropertyDrawer(typeof(InputActionIdAttribute))]
    public sealed class InputActionIdPropertyDrawer : PropertyDrawer
    {
        private InputActionAsset _asset;

        private static readonly GUIContent SelectorContent = new GUIContent();
        private static readonly GUIContent WarningContent = new GUIContent();
        private static readonly GUIContent SchemaErrorContent = new GUIContent();

        private InputReferenceEditorUtility.Option[] _tooltipOptions;
        private string _tooltipValue;
        private int _tooltipMatches = -1;
        private string _tooltip;
        private string _warningMapId;
        private string _warningValue;
        private int _warningKind = -1;
        private string _warning;
        private string _sourcePropertyPath;
        private string _mapPropertyName;
        private string _mapPropertyPath;
        private string _schemaErrorMapPropertyName;
        private string _schemaError;

        public override void OnGUI(
            Rect position,
            SerializedProperty property,
            GUIContent label)
        {
            EditorGUI.BeginProperty(position, label, property);
            EditorUiProperty.ContentScope contentScope =
                new EditorUiProperty.ContentScope(position);
            try
            {
                Rect contentPosition = contentScope.Position;
                InputActionIdAttribute actionAttribute =
                    (InputActionIdAttribute)attribute;
                SerializedProperty mapProperty = FindMapProperty(
                    property,
                    actionAttribute.MapPropertyName);

                if (property.propertyType != SerializedPropertyType.String ||
                    mapProperty == null ||
                    mapProperty.propertyType != SerializedPropertyType.String)
                {
                    string schemaError = GetSchemaError(
                        actionAttribute.MapPropertyName);
                    EditorGUI.HelpBox(
                        contentPosition,
                        schemaError,
                        MessageType.Error);
                    return;
                }

                InputReferenceEditorUtility.DrawContext(ref contentPosition, ref _asset);

                bool isMixed = property.hasMultipleDifferentValues;
                bool mapIsMixed = mapProperty.hasMultipleDifferentValues;
                string mapId = mapIsMixed
                    ? string.Empty
                    : mapProperty.stringValue;
                bool canSelect = !mapIsMixed &&
                                 !string.IsNullOrEmpty(mapId);
                bool cacheReady = _asset != null;
                InputReferenceEditorUtility.Option[] options =
                    InputReferenceEditorUtility.GetScopedOptions(_asset, mapId);
                string value = isMixed ? string.Empty : property.stringValue;
                int matches = cacheReady && canSelect && !isMixed
                    ? InputReferenceEditorUtility.CountMatches(options, value)
                    : 0;
                bool missing = cacheReady &&
                               canSelect &&
                               !isMixed &&
                               !string.IsNullOrEmpty(value) &&
                               matches == 0;
                bool ambiguous = cacheReady &&
                                 canSelect &&
                                 !isMixed &&
                                 matches > 1;
                string warning = GetWarning(
                    mapId,
                    value,
                    missing,
                    ambiguous);
                float messageHeight = GetMessageHeight(
                    warning,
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

                EditorUiProperty.SelectorState state = GetState(
                    isMixed,
                    cacheReady,
                    canSelect,
                    value,
                    missing,
                    ambiguous);
                GUIContent content = CreateContent(
                    options,
                    value,
                    matches,
                    isMixed,
                    mapIsMixed,
                    canSelect,
                    cacheReady,
                    state);
                using (EditorUiProperty.AuthoringBusyScope())
                using (new EditorGUI.DisabledScope(_asset == null))
                {
                    if (EditorUiProperty.DrawSelector(
                            layout.Control,
                            content,
                            state,
                            canSelect))
                    {
                        InputReferenceEditorUtility.Option[] pickerOptions =
                            InputReferenceEditorUtility.GetScopedOptions(_asset, mapId, true);
                        UnityEngine.Object[] targets =
                            property.serializedObject.targetObjects;
                        string propertyPath = property.propertyPath;
                        property.serializedObject.ApplyModifiedProperties();
                        InputActionAsset selectedAsset = _asset;
                        string assetJson = selectedAsset.ToJson();
                        EditorUiSelectionSnapshot snapshot = new EditorUiSelectionSnapshot(targets);
                        string mapPath = mapProperty.propertyPath;
                        PopupWindow.Show(
                            layout.Control,
                            new InputReferencePicker(
                                $"Select Action from {mapId}",
                                pickerOptions,
                                value,
                                selected => _asset == selectedAsset &&
                                    InputReferenceEditorUtility.TryApplySelection(
                                        targets, propertyPath, selected, selectedAsset,
                                        assetJson, snapshot, mapPath, mapId)));

                    }
                }

                DrawWarning(
                    layout.Message,
                    warning);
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
            InputActionIdAttribute actionAttribute =
                (InputActionIdAttribute)attribute;
            SerializedProperty mapProperty = FindMapProperty(
                property,
                actionAttribute.MapPropertyName);
            if (property.propertyType != SerializedPropertyType.String ||
                mapProperty == null ||
                mapProperty.propertyType != SerializedPropertyType.String)
            {
                SchemaErrorContent.text = GetSchemaError(
                    actionAttribute.MapPropertyName);
                return EditorUiProperty.GetHelpBoxHeight(
                    SchemaErrorContent,
                    EditorUiProperty.GetCurrentContentWidth());
            }

            bool isMixed = property.hasMultipleDifferentValues;
            bool mapIsMixed = mapProperty.hasMultipleDifferentValues;
            string mapId = mapIsMixed ? string.Empty : mapProperty.stringValue;
            bool canValidate = !mapIsMixed && !string.IsNullOrEmpty(mapId);
            bool ready = _asset != null;
            InputReferenceEditorUtility.Option[] options =
                InputReferenceEditorUtility.GetScopedOptions(_asset, mapId);
            int matches = ready && canValidate && !isMixed
                ? InputReferenceEditorUtility.CountMatches(
                    options,
                    property.stringValue)
                : 0;
            bool warning = ready &&
                           canValidate &&
                           !isMixed &&
                           !string.IsNullOrEmpty(property.stringValue) &&
                           matches != 1;
            float availableWidth = EditorUiProperty.GetCurrentContentWidth();
            float messageHeight = GetMessageHeight(
                GetWarning(
                    mapId,
                    property.stringValue,
                    warning && matches == 0,
                    warning && matches > 1),
                availableWidth);
            return EditorGUIUtility.singleLineHeight + EditorGUIUtility.standardVerticalSpacing +
                EditorUiProperty.GetHeight(
                availableWidth,
                EditorGUIUtility.singleLineHeight,
                EditorUiProperty.GetLabelWidth(label),
                false,
                0f,
                messageHeight);
        }

        private static void DrawWarning(
            Rect position,
            string warning)
        {
            if (string.IsNullOrEmpty(warning))
            {
                return;
            }

            EditorGUI.HelpBox(position, warning, MessageType.Warning);
        }

        private string GetWarning(
            string mapId,
            string value,
            bool missing,
            bool ambiguous)
        {
            int kind = missing ? 1 : ambiguous ? 2 : 0;
            if (kind == 0)
            {
                return null;
            }

            if (_warningKind == kind &&
                string.Equals(
                    _warningMapId,
                    mapId,
                    System.StringComparison.Ordinal) &&
                string.Equals(
                    _warningValue,
                    value,
                    System.StringComparison.Ordinal))
            {
                return _warning;
            }

            _warningKind = kind;
            _warningMapId = mapId;
            _warningValue = value;
            _warning = missing
                ? $"Input action '{value}' does not exist in map '{mapId}'."
                : $"Input action '{mapId}/{value}' exists in multiple entries in the " +
                  "selected InputActionAsset and is ambiguous.";
            return _warning;
        }

        private static float GetMessageHeight(string warning, float width)
        {
            if (string.IsNullOrEmpty(warning))
            {
                return 0f;
            }

            WarningContent.text = warning;
            return EditorUiProperty.GetHelpBoxHeight(WarningContent, width);
        }

        private GUIContent CreateContent(
            InputReferenceEditorUtility.Option[] options,
            string value,
            int matches,
            bool isMixed,
            bool mapIsMixed,
            bool canSelect,
            bool cacheReady,
            EditorUiProperty.SelectorState state)
        {
            if (isMixed)
            {
                return EditorUiProperty.UpdateSelectorContent(
                    SelectorContent,
                    string.Empty,
                    "Select Action…",
                    EditorUiProperty.SelectorState.Mixed);
            }

            if (mapIsMixed)
            {
                return EditorUiProperty.UpdateContent(
                    SelectorContent,
                    "Choose one map first",
                    "Selected objects use different Input Map IDs.");
            }

            if (!canSelect)
            {
                return EditorUiProperty.UpdateContent(
                    SelectorContent,
                    string.IsNullOrEmpty(value) ? "Select Map first" : value,
                    "Assign an Input Map ID before selecting an action.");
            }

            if (!cacheReady)
            {
                return EditorUiProperty.UpdateSelectorContent(
                    SelectorContent,
                    value,
                    "Select Action…",
                    state,
                    "Select the Input Asset Context used by this consumer.");
            }

            return EditorUiProperty.UpdateSelectorContent(
                SelectorContent,
                value,
                "Select Action…",
                state,
                GetTooltip(options, value, matches));
        }

        private static EditorUiProperty.SelectorState GetState(
            bool isMixed,
            bool cacheReady,
            bool canSelect,
            string value,
            bool isMissing,
            bool isAmbiguous)
        {
            if (isMixed)
            {
                return EditorUiProperty.SelectorState.Mixed;
            }

            if (isMissing)
            {
                return EditorUiProperty.SelectorState.Missing;
            }

            if (isAmbiguous)
            {
                return EditorUiProperty.SelectorState.Ambiguous;
            }

            if (canSelect && !cacheReady)
            {
                return EditorUiProperty.SelectorState.Loading;
            }

            return canSelect && string.IsNullOrEmpty(value)
                ? EditorUiProperty.SelectorState.Empty
                : EditorUiProperty.SelectorState.Normal;
        }

        private string GetTooltip(
            InputReferenceEditorUtility.Option[] options,
            string value,
            int matches)
        {
            if (ReferenceEquals(_tooltipOptions, options) &&
                _tooltipMatches == matches &&
                string.Equals(
                    _tooltipValue,
                    value,
                    System.StringComparison.Ordinal))
            {
                return _tooltip;
            }

            _tooltipOptions = options;
            _tooltipValue = value;
            _tooltipMatches = matches;
            if (matches == 1 &&
                InputReferenceEditorUtility.TryGetUniqueOption(
                    options,
                    value,
                    out InputReferenceEditorUtility.Option option))
            {
                _tooltip = option.Detail;
                return _tooltip;
            }

            _tooltip = matches > 1
                ? "The selected Input Asset Context has duplicate action IDs."
                : value;
            return _tooltip;
        }

        private SerializedProperty FindMapProperty(
            SerializedProperty property,
            string mapPropertyName)
        {
            string sourcePropertyPath = property.propertyPath;
            if (!string.Equals(
                    _sourcePropertyPath,
                    sourcePropertyPath,
                    System.StringComparison.Ordinal) ||
                !string.Equals(
                    _mapPropertyName,
                    mapPropertyName,
                    System.StringComparison.Ordinal))
            {
                _sourcePropertyPath = sourcePropertyPath;
                _mapPropertyName = mapPropertyName;
                _mapPropertyPath = InputReferenceEditorUtility.GetSiblingPath(
                    sourcePropertyPath,
                    mapPropertyName);
            }

            return property.serializedObject.FindProperty(_mapPropertyPath);
        }

        private string GetSchemaError(string mapPropertyName)
        {
            if (string.Equals(
                    _schemaErrorMapPropertyName,
                    mapPropertyName,
                    System.StringComparison.Ordinal))
            {
                return _schemaError;
            }

            _schemaErrorMapPropertyName = mapPropertyName;
            _schemaError =
                "InputActionId requires a string field and a paired " +
                $"string map field named '{mapPropertyName}'.";
            return _schemaError;
        }
    }
}
