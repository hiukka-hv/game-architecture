using System;
using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.UINavigation.Editor
{
    [CustomPropertyDrawer(typeof(PopupRouteAttribute))]
    public sealed class PopupRoutePropertyDrawer : PropertyDrawer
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
                    "PopupRoute can only be used on a string field.",
                    MessageType.Error);
                EditorGUI.EndProperty();
                return;
            }

            PopupRouteAttribute popupAttribute =
                (PopupRouteAttribute)attribute;
            Type requiredType = popupAttribute.RequiredTargetType;

            if (requiredType != null &&
                !typeof(UnityUINavigationPopup).IsAssignableFrom(
                    requiredType))
            {
                EditorGUI.HelpBox(
                    position,
                    $"PopupRoute filter '{requiredType.FullName}' must derive " +
                    "from UnityUINavigationPopup.",
                    MessageType.Error);
                EditorGUI.EndProperty();
                return;
            }

            UINavigationCatalogEditorUtility.PopupOption[] options =
                UINavigationCatalogEditorUtility.GetPopupOptions(
                    requiredType);
            int currentIndex = FindCurrentIndex(
                options,
                property.stringValue);
            bool missing =
                !string.IsNullOrEmpty(property.stringValue) &&
                currentIndex < 0;
            GUIContent[] labels = BuildLabels(
                options,
                property.stringValue,
                missing);
            int displayedIndex = missing
                ? labels.Length - 1
                : currentIndex + 1;
            Rect fieldRect = position;
            fieldRect.height = EditorGUIUtility.singleLineHeight;

            EditorGUI.showMixedValue =
                property.hasMultipleDifferentValues;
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
                warningRect.y +=
                    EditorGUIUtility.singleLineHeight + Spacing;
                warningRect.height =
                    EditorGUIUtility.singleLineHeight * 2f;
                EditorGUI.HelpBox(
                    warningRect,
                    $"Popup route '{property.stringValue}' is not present in " +
                    "a valid UINavigationCatalog.",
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

            PopupRouteAttribute popupAttribute =
                (PopupRouteAttribute)attribute;
            Type requiredType = popupAttribute.RequiredTargetType;

            if (requiredType != null &&
                !typeof(UnityUINavigationPopup).IsAssignableFrom(
                    requiredType))
            {
                return EditorGUIUtility.singleLineHeight * 2f;
            }

            UINavigationCatalogEditorUtility.PopupOption[] options =
                UINavigationCatalogEditorUtility.GetPopupOptions(
                    requiredType);
            bool missing =
                !string.IsNullOrEmpty(property.stringValue) &&
                FindCurrentIndex(options, property.stringValue) < 0;

            return missing
                ? EditorGUIUtility.singleLineHeight * 3f + Spacing
                : EditorGUIUtility.singleLineHeight;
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

        private static GUIContent[] BuildLabels(
            UINavigationCatalogEditorUtility.PopupOption[] options,
            string currentRoute,
            bool includeMissing)
        {
            int extra = includeMissing ? 2 : 1;
            GUIContent[] labels =
                new GUIContent[options.Length + extra];
            labels[0] = new GUIContent("<None>");

            for (int index = 0; index < options.Length; index++)
            {
                labels[index + 1] =
                    new GUIContent(options[index].Label);
            }

            if (includeMissing)
            {
                labels[labels.Length - 1] =
                    new GUIContent($"<Missing: {currentRoute}>");
            }

            return labels;
        }
    }
}
