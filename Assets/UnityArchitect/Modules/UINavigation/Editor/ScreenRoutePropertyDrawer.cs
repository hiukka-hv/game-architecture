using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;

namespace UnityArchitect.Platforms.Unity.UINavigation.Editor
{
    [CustomPropertyDrawer(typeof(ScreenRouteAttribute))]
    public sealed class ScreenRoutePropertyDrawer : PropertyDrawer
    {
        private static readonly GUIContent SelectorContent = new GUIContent();
        private static readonly GUIContent WarningContent = new GUIContent();
        private static readonly GUIContent SchemaErrorContent = new GUIContent(
            "ScreenRoute can only be used on a string field.");

        private readonly UINavigationRouteContext _context = new UINavigationRouteContext();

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

                _context.Draw(ref contentPosition);

                bool isMixed = property.hasMultipleDifferentValues;
                bool cacheReady = _context.IsReady;
                UINavigationRouteEditorUtility.ScreenOption[] options = _context.GetScreens();
                string value = isMixed ? string.Empty : property.stringValue;
                int currentIndex = cacheReady && !isMixed
                    ? UINavigationRouteEditorUtility.FindRouteIndex(
                        options,
                        value)
                    : -1;
                int matches = cacheReady && !isMixed
                    ? UINavigationRouteEditorUtility.CountRouteMatches(
                        options,
                        value)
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
                    "Select Screen…",
                    state,
                    !cacheReady
                        ? "Select a loaded scene Installer Context first."
                        : ambiguous
                        ? "Multiple loaded screens define this route."
                        : currentIndex >= 0
                        ? options[currentIndex].Detail
                        : value);

                using (EditorUiProperty.AuthoringBusyScope())
                using (new EditorGUI.DisabledScope(!cacheReady))
                {
                    if (EditorUiProperty.DrawSelector(
                            layout.Control,
                            content,
                            state))
                    {
                        UINavigationRouteEditorUtility.ScreenOption[] refreshedOptions =
                            _context.GetScreens(true);
                        property.serializedObject.ApplyModifiedProperties();
                        PopupWindow.Show(
                            layout.Control,
                            new UINavigationRoutePicker(
                                "Select Screen Route",
                                BuildPickerOptions(refreshedOptions),
                                value,
                                property.serializedObject.targetObjects,
                                property.propertyPath,
                                () => BuildPickerOptions(_context.GetScreens(true)),
                                _context.CaptureGuard()));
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
                    SchemaErrorContent,
                    EditorUiProperty.GetCurrentContentWidth());
            }

            bool isMixed = property.hasMultipleDifferentValues;
            bool ready = _context.IsReady;
            UINavigationRouteEditorUtility.ScreenOption[] options = _context.GetScreens();
            int matches = ready && !isMixed
                ? UINavigationRouteEditorUtility.CountRouteMatches(
                    options,
                    property.stringValue)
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
            return EditorGUIUtility.singleLineHeight +
                EditorGUIUtility.standardVerticalSpacing + EditorUiProperty.GetHeight(
                availableWidth,
                EditorGUIUtility.singleLineHeight,
                EditorUiProperty.GetLabelWidth(label),
                false,
                0f,
                messageHeight);
        }

        private static UINavigationRoutePicker.Option[] BuildPickerOptions(
            UINavigationRouteEditorUtility.ScreenOption[] options)
        {
            UINavigationRoutePicker.Option[] pickerOptions =
                new UINavigationRoutePicker.Option[options.Length];
            for (int index = 0; index < options.Length; index++)
            {
                UINavigationRouteEditorUtility.ScreenOption option =
                    options[index];
                pickerOptions[index] = new UINavigationRoutePicker.Option(
                    option.Route,
                    option.Label,
                    option.Detail,
                    UINavigationRouteEditorUtility.CountRouteMatches(
                        options,
                        option.Route));
            }

            return pickerOptions;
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
                ? $"Screen route '{value}' is not present in a loaded UI " +
                  "Navigation Installer selected as context."
                : ambiguous
                    ? $"Screen route '{value}' belongs to more than one " +
                      "loaded screen."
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
    }
}
