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
            GUIContent[] labels =
                UINavigationRouteEditorUtility.BuildLabels(
                    options,
                    property.stringValue,
                    missing);
            int displayedIndex = missing
                ? labels.Length - 1
                : currentIndex + 1;
            Rect fieldRect = position;
            fieldRect.height = EditorGUIUtility.singleLineHeight;

            EditorGUI.showMixedValue = property.hasMultipleDifferentValues;
            EditorGUI.BeginChangeCheck();
            int nextIndex = EditorGUI.Popup(
                fieldRect,
                label,
                displayedIndex,
                labels);

            if (EditorGUI.EndChangeCheck())
            {
                property.stringValue = nextIndex <= 0
                    ? string.Empty
                    : nextIndex <= options.Length
                        ? options[nextIndex - 1].Route
                        : property.stringValue;
            }

            EditorGUI.showMixedValue = false;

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
