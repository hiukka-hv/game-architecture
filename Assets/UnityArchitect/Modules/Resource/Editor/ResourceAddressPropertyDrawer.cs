using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;

namespace UnityArchitect.Platforms.Unity.Resource.Editor
{
    [CustomPropertyDrawer(typeof(ResourceAddressAttribute))]
    public sealed class ResourceAddressPropertyDrawer : PropertyDrawer
    {
        private static readonly GUIContent SelectorContent = new GUIContent();
        private static readonly GUIContent WarningContent = new GUIContent();
        private static readonly GUIContent SchemaErrorContent = new GUIContent(
            "ResourceAddress can only be used on a string field.");

        private ResourceAddressEditorUtility.ResourceOption[] _tooltipOptions;
        private string _tooltipValue;
        private int _tooltipMatches = -1;
        private string _tooltip;
        private string _warningValue;
        private int _warningKind = -1;
        private string _warning;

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
                if (property.propertyType != SerializedPropertyType.String)
                {
                    EditorGUI.HelpBox(
                        contentPosition,
                        SchemaErrorContent.text,
                        MessageType.Error);
                    return;
                }

                ResourceAddressAttribute addressAttribute =
                    (ResourceAddressAttribute)attribute;
                bool isMixed = property.hasMultipleDifferentValues;
                bool cacheReady =
                    ResourceAddressEditorUtility.TryGetCachedOptions(
                        addressAttribute.AssetType,
                        addressAttribute.AddressPrefix,
                        out ResourceAddressEditorUtility.ResourceOption[] options);
                string value = isMixed ? string.Empty : property.stringValue;
                int matches = cacheReady && !isMixed
                    ? ResourceAddressEditorUtility.CountMatches(options, value)
                    : 0;
                bool missing = cacheReady &&
                               !isMixed &&
                               !string.IsNullOrEmpty(value) &&
                               matches == 0;
                bool ambiguous = cacheReady && !isMixed && matches > 1;
                string warning = GetWarning(value, missing, ambiguous);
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
                    value,
                    missing,
                    ambiguous);
                GUIContent content = EditorUiProperty.UpdateSelectorContent(
                    SelectorContent,
                    value,
                    "Select Resource…",
                    state,
                    cacheReady
                        ? GetTooltip(options, value, matches)
                        : "Resources are refreshing; open to refresh now.");

                using (EditorUiProperty.AuthoringBusyScope())
                {
                    if (EditorUiProperty.DrawSelector(
                            layout.Control,
                            content,
                            state))
                    {
                        ResourceAddressEditorUtility.ResourceOption[]
                            pickerOptions =
                            ResourceAddressEditorUtility.GetOptions(
                                addressAttribute.AssetType,
                                addressAttribute.AddressPrefix);
                        UnityEngine.Object[] targets =
                            property.serializedObject.targetObjects;
                        string propertyPath = property.propertyPath;
                        property.serializedObject.ApplyModifiedProperties();
                        EditorUiSelectionSnapshot snapshot = new EditorUiSelectionSnapshot(targets);
                        PopupWindow.Show(
                            layout.Control,
                            new ResourceAddressPicker(
                                pickerOptions,
                                value,
                                selected => ResourceAddressEditorUtility
                                    .TryApplySelection(
                                        targets,
                                        propertyPath,
                                        selected, snapshot, pickerOptions,
                                        addressAttribute.AssetType, addressAttribute.AddressPrefix)));
                    }
                }

                DrawWarning(layout.Message, warning);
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
            if (property.propertyType != SerializedPropertyType.String)
            {
                return EditorUiProperty.GetHelpBoxHeight(
                    SchemaErrorContent,
                    EditorUiProperty.GetCurrentContentWidth());
            }

            ResourceAddressAttribute addressAttribute =
                (ResourceAddressAttribute)attribute;
            bool isMixed = property.hasMultipleDifferentValues;
            bool ready = ResourceAddressEditorUtility.TryGetCachedOptions(
                addressAttribute.AssetType,
                addressAttribute.AddressPrefix,
                out ResourceAddressEditorUtility.ResourceOption[] options);
            int matches = ready && !isMixed
                ? ResourceAddressEditorUtility.CountMatches(
                    options,
                    property.stringValue)
                : 0;
            bool warning = ready &&
                           !isMixed &&
                           !string.IsNullOrEmpty(property.stringValue) &&
                           matches != 1;
            float availableWidth = EditorUiProperty.GetCurrentContentWidth();
            float messageHeight = GetMessageHeight(
                GetWarning(
                    property.stringValue,
                    warning && matches == 0,
                    warning && matches > 1),
                availableWidth);
            return EditorUiProperty.GetHeight(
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
                    _warningValue,
                    value,
                    System.StringComparison.Ordinal))
            {
                return _warning;
            }

            _warningKind = kind;
            _warningValue = value;
            _warning = missing
                ? $"Address '{value}' is not compatible with this resource " +
                  "field's type and prefix filters."
                : $"Address '{value}' is registered more than once and is " +
                  "ambiguous.";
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

        private static EditorUiProperty.SelectorState GetState(
            bool isMixed,
            bool cacheReady,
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

            if (!cacheReady)
            {
                return EditorUiProperty.SelectorState.Loading;
            }

            return string.IsNullOrEmpty(value)
                ? EditorUiProperty.SelectorState.Empty
                : EditorUiProperty.SelectorState.Normal;
        }

        private string GetTooltip(
            ResourceAddressEditorUtility.ResourceOption[] options,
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
                ResourceAddressEditorUtility.TryGetUniqueOption(
                    options,
                    value,
                    out ResourceAddressEditorUtility.ResourceOption option))
            {
                _tooltip = option.Detail;
                return _tooltip;
            }

            _tooltip = matches > 1
                ? "Multiple Addressable entries use this address."
                : value;
            return _tooltip;
        }
    }
}
