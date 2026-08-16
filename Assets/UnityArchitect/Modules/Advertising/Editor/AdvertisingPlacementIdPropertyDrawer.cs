using System;
using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Advertising.Editor
{
    [CustomPropertyDrawer(typeof(AdvertisingPlacementIdAttribute))]
    public sealed class AdvertisingPlacementIdPropertyDrawer : PropertyDrawer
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
                    "AdvertisingPlacementId can only be used on a string field.",
                    MessageType.Error);
                EditorGUI.EndProperty();
                return;
            }

            AdvertisingCatalogEditorUtility.PlacementOption[] options =
                GetPlacementOptions();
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

            EditorGUI.showMixedValue = property.hasMultipleDifferentValues;
            EditorGUI.BeginChangeCheck();
            int nextIndex;

            using (new EditorGUI.DisabledScope(
                       EditorApplication.isPlayingOrWillChangePlaymode))
            {
                nextIndex = EditorGUI.Popup(
                    fieldRect,
                    label,
                    displayedIndex,
                    labels);
            }

            if (EditorGUI.EndChangeCheck())
            {
                property.stringValue = nextIndex <= 0
                    ? string.Empty
                    : nextIndex <= options.Length
                        ? options[nextIndex - 1].Id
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
                    CreateMissingMessage(property.stringValue),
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

            AdvertisingCatalogEditorUtility.PlacementOption[] options =
                GetPlacementOptions();
            bool missing =
                !string.IsNullOrEmpty(property.stringValue) &&
                FindCurrentIndex(options, property.stringValue) < 0;

            return missing
                ? EditorGUIUtility.singleLineHeight * 3f + Spacing
                : EditorGUIUtility.singleLineHeight;
        }

        private AdvertisingCatalogEditorUtility.PlacementOption[]
            GetPlacementOptions()
        {
            var placementAttribute =
                (AdvertisingPlacementIdAttribute)attribute;
            if (!placementAttribute.HasBehaviorFilter)
            {
                return AdvertisingCatalogEditorUtility.GetPlacementOptions();
            }

            return placementAttribute.HasFormatFilter
                ? AdvertisingCatalogEditorUtility.GetPlacementOptions(
                    placementAttribute.Behavior,
                    placementAttribute.FormatKey)
                : AdvertisingCatalogEditorUtility.GetPlacementOptions(
                    placementAttribute.Behavior);
        }

        private string CreateMissingMessage(string placementId)
        {
            var placementAttribute =
                (AdvertisingPlacementIdAttribute)attribute;
            return placementAttribute.HasFormatFilter
                ? $"Advertising placement key '{placementId}' is missing or does not use format '{placementAttribute.FormatKey}'."
                : placementAttribute.HasBehaviorFilter
                    ? $"Advertising placement key '{placementId}' is missing or does not use {placementAttribute.Behavior} behavior."
                : $"Advertising placement key '{placementId}' is not present in a valid AdvertisingCatalog.";
        }

        private static int FindCurrentIndex(
            AdvertisingCatalogEditorUtility.PlacementOption[] options,
            string id)
        {
            for (int index = 0; index < options.Length; index++)
            {
                if (string.Equals(
                        options[index].Id,
                        id,
                        StringComparison.Ordinal))
                {
                    return index;
                }
            }

            return -1;
        }

        private static GUIContent[] BuildLabels(
            AdvertisingCatalogEditorUtility.PlacementOption[] options,
            string currentId,
            bool includeMissing)
        {
            int extra = includeMissing ? 2 : 1;
            var labels = new GUIContent[options.Length + extra];
            labels[0] = new GUIContent("<None>");

            for (int index = 0; index < options.Length; index++)
            {
                labels[index + 1] = new GUIContent(options[index].Label);
            }

            if (includeMissing)
            {
                labels[labels.Length - 1] =
                    new GUIContent($"<Missing: {currentId}>");
            }

            return labels;
        }
    }
}
