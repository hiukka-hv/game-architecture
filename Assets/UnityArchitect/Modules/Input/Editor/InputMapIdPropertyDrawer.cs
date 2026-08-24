using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Input.Editor
{
    [CustomPropertyDrawer(typeof(InputMapIdAttribute))]
    public sealed class InputMapIdPropertyDrawer : PropertyDrawer
    {
        private const float Spacing = 2f;

        public override void OnGUI(
            Rect position,
            SerializedProperty property,
            GUIContent label)
        {
            EditorGUI.BeginProperty(position, label, property);
            if (property.propertyType != SerializedPropertyType.String)
            {
                EditorGUI.HelpBox(
                    position,
                    "InputMapId can only be used on a string field.",
                    MessageType.Error);
                EditorGUI.EndProperty();
                return;
            }

            bool cacheReady =
                InputReferenceEditorUtility.TryGetCachedMapOptions(
                    out InputReferenceEditorUtility.Option[] options);
            string value = property.hasMultipleDifferentValues
                ? string.Empty
                : property.stringValue;
            int matches = cacheReady
                ? InputReferenceEditorUtility.CountMatches(options, value)
                : 0;
            bool missing = cacheReady &&
                           !string.IsNullOrEmpty(value) &&
                           matches == 0;
            bool ambiguous = cacheReady && matches > 1;
            Rect fieldRect = position;
            fieldRect.height = EditorGUIUtility.singleLineHeight;
            Rect valueRect = EditorGUI.PrefixLabel(fieldRect, label);
            string display = property.hasMultipleDifferentValues
                ? "—"
                : !cacheReady
                    ? "Open to discover input maps..."
                    : string.IsNullOrEmpty(value)
                        ? "Select Input Map..."
                        : value;

            using (new EditorGUI.DisabledScope(
                       EditorApplication.isPlayingOrWillChangePlaymode))
            {
                if (EditorGUI.DropdownButton(
                        valueRect,
                        new GUIContent(display, value),
                        FocusType.Keyboard,
                        EditorStyles.popup))
                {
                    InputReferenceEditorUtility.Option[] pickerOptions =
                        InputReferenceEditorUtility.GetMapOptions();
                    UnityEngine.Object[] targets =
                        property.serializedObject.targetObjects;
                    string propertyPath = property.propertyPath;
                    PopupWindow.Show(
                        valueRect,
                        new InputReferencePicker(
                            "Select Input Map",
                            pickerOptions,
                            value,
                            selected => InputReferenceEditorUtility
                                .ApplySelection(
                                    targets,
                                    propertyPath,
                                    selected)));
                }
            }

            DrawWarning(position, value, missing, ambiguous);
            EditorGUI.EndProperty();
        }

        public override float GetPropertyHeight(
            SerializedProperty property,
            GUIContent label)
        {
            if (property.propertyType != SerializedPropertyType.String)
            {
                return EditorGUIUtility.singleLineHeight * 2f;
            }

            bool ready = InputReferenceEditorUtility.TryGetCachedMapOptions(
                out InputReferenceEditorUtility.Option[] options);
            int matches = ready
                ? InputReferenceEditorUtility.CountMatches(
                    options,
                    property.stringValue)
                : 0;
            bool warning = ready &&
                           !string.IsNullOrEmpty(property.stringValue) &&
                           matches != 1;
            return warning
                ? EditorGUIUtility.singleLineHeight * 3f + Spacing
                : EditorGUIUtility.singleLineHeight;
        }

        private static void DrawWarning(
            Rect position,
            string value,
            bool missing,
            bool ambiguous)
        {
            if (!missing && !ambiguous)
            {
                return;
            }

            Rect warningRect = position;
            warningRect.y += EditorGUIUtility.singleLineHeight + Spacing;
            warningRect.height = EditorGUIUtility.singleLineHeight * 2f;
            string message = missing
                ? $"Input map '{value}' does not exist in an imported " +
                  "InputActionAsset."
                : $"Input map '{value}' exists in more than one " +
                  "InputActionAsset and is ambiguous.";
            EditorGUI.HelpBox(warningRect, message, MessageType.Warning);
        }
    }
}
