using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.UINavigation.Editor
{
    [CustomPropertyDrawer(typeof(ScreenRouteAttribute))]
    public sealed class ScreenRoutePropertyDrawer : PropertyDrawer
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
                    "ScreenRoute can only be used on a string field.",
                    MessageType.Error);
                EditorGUI.EndProperty();
                return;
            }

            UINavigationRouteEditorUtility.ScreenOption[] options =
                UINavigationRouteEditorUtility.GetRegisteredScreenOptions();
            int currentIndex =
                UINavigationRouteEditorUtility.FindRouteIndex(
                    options,
                    property.stringValue);
            bool missing =
                !string.IsNullOrEmpty(property.stringValue) &&
                currentIndex < 0;
            Rect fieldRect = position;
            fieldRect.height = EditorGUIUtility.singleLineHeight;
            Rect buttonRect = EditorGUI.PrefixLabel(fieldRect, label);
            string display = property.hasMultipleDifferentValues
                ? "—"
                : string.IsNullOrEmpty(property.stringValue)
                    ? "None"
                    : missing
                        ? $"Missing: {property.stringValue}"
                        : options[currentIndex].Label;
            if (EditorGUI.DropdownButton(
                    buttonRect,
                    new GUIContent(display),
                    FocusType.Keyboard,
                    EditorStyles.popup))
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
                        $"{option.Installer.name}  ·  " +
                        AssetDatabase.GetAssetPath(option.Installer));
                }

                PopupWindow.Show(
                    buttonRect,
                    new UINavigationRoutePicker(
                        "Select Screen Route",
                        pickerOptions,
                        property.stringValue,
                        property.serializedObject.targetObjects,
                        property.propertyPath));
            }

            if (missing)
            {
                Rect warningRect = position;
                warningRect.y += EditorGUIUtility.singleLineHeight + Spacing;
                warningRect.height = EditorGUIUtility.singleLineHeight * 2f;
                EditorGUI.HelpBox(
                    warningRect,
                    $"Screen route '{property.stringValue}' is not present " +
                    "in the Targets of a loaded UI Navigation Installer.",
                    MessageType.Warning);
            }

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

            UINavigationRouteEditorUtility.ScreenOption[] options =
                UINavigationRouteEditorUtility.GetRegisteredScreenOptions();
            bool missing =
                !string.IsNullOrEmpty(property.stringValue) &&
                UINavigationRouteEditorUtility.FindRouteIndex(
                    options,
                    property.stringValue) < 0;

            return missing
                ? EditorGUIUtility.singleLineHeight * 3f + Spacing
                : EditorGUIUtility.singleLineHeight;
        }
    }
}
