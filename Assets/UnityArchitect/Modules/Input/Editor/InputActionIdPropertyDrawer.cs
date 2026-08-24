using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Input.Editor
{
    [CustomPropertyDrawer(typeof(InputActionIdAttribute))]
    public sealed class InputActionIdPropertyDrawer : PropertyDrawer
    {
        private const float Spacing = 2f;

        public override void OnGUI(
            Rect position,
            SerializedProperty property,
            GUIContent label)
        {
            EditorGUI.BeginProperty(position, label, property);
            InputActionIdAttribute actionAttribute =
                (InputActionIdAttribute)attribute;
            SerializedProperty mapProperty =
                InputReferenceEditorUtility.FindSibling(
                    property,
                    actionAttribute.MapPropertyName);

            if (property.propertyType != SerializedPropertyType.String ||
                mapProperty == null ||
                mapProperty.propertyType != SerializedPropertyType.String)
            {
                EditorGUI.HelpBox(
                    position,
                    "InputActionId requires a string field and a paired " +
                    $"string map field named '{actionAttribute.MapPropertyName}'.",
                    MessageType.Error);
                EditorGUI.EndProperty();
                return;
            }

            string mapId = mapProperty.hasMultipleDifferentValues
                ? string.Empty
                : mapProperty.stringValue;
            bool cacheReady =
                InputReferenceEditorUtility.TryGetCachedActionOptions(
                    mapId,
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
                : string.IsNullOrEmpty(mapId)
                    ? "Select an Input Map first"
                    : !cacheReady
                        ? "Open to discover input actions..."
                        : string.IsNullOrEmpty(value)
                            ? "Select Input Action..."
                            : value;

            using (new EditorGUI.DisabledScope(
                       EditorApplication.isPlayingOrWillChangePlaymode ||
                       string.IsNullOrEmpty(mapId)))
            {
                if (EditorGUI.DropdownButton(
                        valueRect,
                        new GUIContent(display, $"{mapId}/{value}"),
                        FocusType.Keyboard,
                        EditorStyles.popup))
                {
                    InputReferenceEditorUtility.Option[] pickerOptions =
                        InputReferenceEditorUtility.GetActionOptions(mapId);
                    UnityEngine.Object[] targets =
                        property.serializedObject.targetObjects;
                    string propertyPath = property.propertyPath;
                    PopupWindow.Show(
                        valueRect,
                        new InputReferencePicker(
                            $"Select Action from {mapId}",
                            pickerOptions,
                            value,
                            selected => InputReferenceEditorUtility
                                .ApplySelection(
                                    targets,
                                    propertyPath,
                                    selected)));
                }
            }

            DrawWarning(position, mapId, value, missing, ambiguous);
            EditorGUI.EndProperty();
        }

        public override float GetPropertyHeight(
            SerializedProperty property,
            GUIContent label)
        {
            InputActionIdAttribute actionAttribute =
                (InputActionIdAttribute)attribute;
            SerializedProperty mapProperty =
                InputReferenceEditorUtility.FindSibling(
                    property,
                    actionAttribute.MapPropertyName);
            if (property.propertyType != SerializedPropertyType.String ||
                mapProperty == null ||
                mapProperty.propertyType != SerializedPropertyType.String)
            {
                return EditorGUIUtility.singleLineHeight * 2f;
            }

            bool ready =
                InputReferenceEditorUtility.TryGetCachedActionOptions(
                    mapProperty.stringValue,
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
            string mapId,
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
                ? $"Input action '{value}' does not exist in map '{mapId}'."
                : $"Input action '{mapId}/{value}' exists in more than one " +
                  "InputActionAsset and is ambiguous.";
            EditorGUI.HelpBox(warningRect, message, MessageType.Warning);
        }
    }
}
