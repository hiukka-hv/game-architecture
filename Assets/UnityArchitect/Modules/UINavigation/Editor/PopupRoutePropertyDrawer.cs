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
            int currentIndex = FindCurrentIndex(options, property.stringValue);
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
                    UINavigationCatalogEditorUtility.PopupOption option =
                        options[index];
                    pickerOptions[index] = new UINavigationRoutePicker.Option(
                        option.Route,
                        option.Label,
                        $"{option.Catalog.name}  ·  " +
                        AssetDatabase.GetAssetPath(option.Prefab));
                }

                PopupWindow.Show(
                    buttonRect,
                    new UINavigationRoutePicker(
                        "Select Popup Route",
                        pickerOptions,
                        property.stringValue,
                        property.serializedObject.targetObjects,
                        property.propertyPath));
            }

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

    }
}
