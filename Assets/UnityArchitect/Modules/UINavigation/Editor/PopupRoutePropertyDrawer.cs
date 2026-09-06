using System;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;

namespace UnityArchitect.Platforms.Unity.UINavigation.Editor
{
    [CustomPropertyDrawer(typeof(PopupRouteAttribute))]
    public sealed class PopupRoutePropertyDrawer : PropertyDrawer
    {
        private static readonly GUIContent SelectorContent = new GUIContent();
        private static readonly GUIContent WarningContent = new GUIContent();
        private static readonly GUIContent PropertyTypeErrorContent =
            new GUIContent(
                "PopupRoute can only be used on a string field.");
        private static readonly GUIContent RequiredTypeErrorContent =
            new GUIContent();

        private string _warningValue;
        private int _warningKind = -1;
        private string _warning;
        private Type _requiredTypeErrorType;
        private string _requiredTypeError;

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
                        PropertyTypeErrorContent.text,
                        MessageType.Error);
                    return;
                }

                PopupRouteAttribute popupAttribute =
                    (PopupRouteAttribute)attribute;
                Type requiredType = popupAttribute.RequiredTargetType;

                if (!IsValidRequiredType(requiredType))
                {
                    RequiredTypeErrorContent.text =
                        GetRequiredTypeError(requiredType);
                    EditorGUI.HelpBox(
                        contentPosition,
                        RequiredTypeErrorContent.text,
                        MessageType.Error);
                    return;
                }

                bool isMixed = property.hasMultipleDifferentValues;
                bool cacheReady = UINavigationCatalogEditorUtility
                    .TryGetCachedPopupOptions(
                        requiredType,
                        out UINavigationCatalogEditorUtility.PopupOption[]
                            options);
                string value = isMixed ? string.Empty : property.stringValue;
                int currentIndex = cacheReady && !isMixed
                    ? FindCurrentIndex(options, value)
                    : -1;
                int matches = cacheReady && !isMixed
                    ? CountMatches(options, value)
                    : 0;
                bool missing = cacheReady &&
                               !isMixed &&
                               !string.IsNullOrEmpty(value) &&
                               matches == 0;
                bool ambiguous = cacheReady &&
                                 !isMixed &&
                                 !string.IsNullOrEmpty(value) &&
                                 matches > 1;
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
                    "Select Popup…",
                    state,
                    !cacheReady
                        ? "Popup routes are refreshing; open to refresh now."
                        : ambiguous
                        ? "Multiple catalogs define this popup route."
                        : currentIndex >= 0
                        ? options[currentIndex].Detail
                        : value);

                using (EditorUiProperty.AuthoringBusyScope())
                {
                    if (EditorUiProperty.DrawSelector(
                            layout.Control,
                            content,
                            state))
                    {
                        UINavigationCatalogEditorUtility.PopupOption[]
                            refreshedOptions =
                                UINavigationCatalogEditorUtility
                                    .GetPopupOptions(requiredType);
                        PopupWindow.Show(
                            layout.Control,
                            new UINavigationRoutePicker(
                                "Select Popup Route",
                                BuildPickerOptions(refreshedOptions),
                                value,
                                property.serializedObject.targetObjects,
                                property.propertyPath));
                    }
                }

                if (missing || ambiguous)
                {
                    EditorGUI.HelpBox(
                        layout.Message,
                        warning,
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
            if (property.propertyType != SerializedPropertyType.String)
            {
                return EditorUiProperty.GetHelpBoxHeight(
                    PropertyTypeErrorContent,
                    EditorUiProperty.GetCurrentContentWidth());
            }

            PopupRouteAttribute popupAttribute =
                (PopupRouteAttribute)attribute;
            Type requiredType = popupAttribute.RequiredTargetType;

            if (!IsValidRequiredType(requiredType))
            {
                RequiredTypeErrorContent.text =
                    GetRequiredTypeError(requiredType);
                return EditorUiProperty.GetHelpBoxHeight(
                    RequiredTypeErrorContent,
                    EditorUiProperty.GetCurrentContentWidth());
            }

            bool isMixed = property.hasMultipleDifferentValues;
            bool ready = UINavigationCatalogEditorUtility
                .TryGetCachedPopupOptions(
                    requiredType,
                    out UINavigationCatalogEditorUtility.PopupOption[] options);
            int matches = ready && !isMixed
                ? CountMatches(options, property.stringValue)
                : 0;
            bool warning = ready &&
                !isMixed &&
                !string.IsNullOrEmpty(property.stringValue) &&
                matches != 1;
            float availableWidth =
                EditorUiProperty.GetCurrentContentWidth();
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

        private static int FindCurrentIndex(
            UINavigationCatalogEditorUtility.PopupOption[] options,
            string route)
        {
            for (int index = 0; index < options.Length; index++)
            {
                if (string.Equals(
                        options[index].Route,
                        route,
                        StringComparison.Ordinal))
                {
                    return index;
                }
            }

            return -1;
        }

        private static int CountMatches(
            UINavigationCatalogEditorUtility.PopupOption[] options,
            string route)
        {
            int matches = 0;
            for (int index = 0; index < options.Length; index++)
            {
                if (string.Equals(
                        options[index].Route,
                        route,
                        StringComparison.Ordinal))
                {
                    matches++;
                }
            }

            return matches;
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
                    StringComparison.Ordinal))
            {
                return _warning;
            }

            _warningKind = kind;
            _warningValue = value;
            _warning = missing
                ? $"Popup route '{value}' is not present in a valid " +
                  "UINavigationCatalog."
                : ambiguous
                    ? $"Popup route '{value}' is present in more than one " +
                      "UINavigationCatalog."
                    : null;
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

        private static UINavigationRoutePicker.Option[] BuildPickerOptions(
            UINavigationCatalogEditorUtility.PopupOption[] options)
        {
            UINavigationRoutePicker.Option[] pickerOptions =
                new UINavigationRoutePicker.Option[options.Length];
            for (int index = 0; index < options.Length; index++)
            {
                UINavigationCatalogEditorUtility.PopupOption option =
                    options[index];
                pickerOptions[index] = new UINavigationRoutePicker.Option(
                    option.Route,
                    option.Label,
                    option.Detail,
                    CountMatches(options, option.Route));
            }

            return pickerOptions;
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

        private static bool IsValidRequiredType(Type requiredType) =>
            requiredType == null ||
            typeof(UnityUINavigationPopup).IsAssignableFrom(requiredType);

        private string GetRequiredTypeError(Type requiredType)
        {
            if (_requiredTypeErrorType == requiredType &&
                !string.IsNullOrEmpty(_requiredTypeError))
            {
                return _requiredTypeError;
            }

            _requiredTypeErrorType = requiredType;
            _requiredTypeError =
                $"PopupRoute filter '{requiredType.FullName}' must derive " +
                "from UnityUINavigationPopup.";
            return _requiredTypeError;
        }
    }
}
