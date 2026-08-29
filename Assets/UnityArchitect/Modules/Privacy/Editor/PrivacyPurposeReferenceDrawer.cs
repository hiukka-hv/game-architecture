using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Privacy.Editor
{
    [CustomPropertyDrawer(typeof(PrivacyPurposeReference))]
    public sealed class PrivacyPurposeReferenceDrawer : PropertyDrawer
    {
        private const float Spacing = 2f;

        public override void OnGUI(
            Rect position,
            SerializedProperty property,
            GUIContent label)
        {
            SerializedProperty catalogProperty =
                property.FindPropertyRelative("catalog");
            SerializedProperty purposeProperty =
                property.FindPropertyRelative("purposeId");

            EditorGUI.BeginProperty(position, label, property);

            if (catalogProperty == null || purposeProperty == null)
            {
                EditorGUI.HelpBox(
                    position,
                    "PrivacyPurposeReference serialization is invalid.",
                    MessageType.Error);
                EditorGUI.EndProperty();
                return;
            }

            Rect catalogRect = position;
            catalogRect.height = EditorGUIUtility.singleLineHeight;
            Rect purposeRect = catalogRect;
            purposeRect.y += EditorGUIUtility.singleLineHeight + Spacing;

            EditorGUI.PropertyField(
                catalogRect,
                catalogProperty,
                new GUIContent(label.text + " Catalog"));

            var catalog = catalogProperty.objectReferenceValue as
                PrivacyConsentCatalog;
            IReadOnlyList<PrivacyConsentEntry> purposes =
                catalog == null
                    ? Array.Empty<PrivacyConsentEntry>()
                    : catalog.Purposes;
            int selectedIndex = FindIndex(
                purposes,
                purposeProperty.stringValue);
            bool missing = catalog != null &&
                !string.IsNullOrWhiteSpace(purposeProperty.stringValue) &&
                selectedIndex < 0;
            GUIContent[] options = BuildOptions(
                purposes,
                purposeProperty.stringValue,
                missing,
                catalog == null);
            int displayedIndex = missing
                ? options.Length - 1
                : selectedIndex + 1;

            EditorGUI.BeginChangeCheck();

            using (new EditorGUI.DisabledScope(
                       catalog == null ||
                       EditorApplication.isPlayingOrWillChangePlaymode))
            {
                displayedIndex = EditorGUI.Popup(
                    purposeRect,
                    new GUIContent("Purpose"),
                    displayedIndex,
                    options);
            }

            if (EditorGUI.EndChangeCheck())
            {
                purposeProperty.stringValue = displayedIndex <= 0
                    ? string.Empty
                    : displayedIndex <= purposes.Count
                        ? purposes[displayedIndex - 1]?.Id ?? string.Empty
                        : purposeProperty.stringValue;
            }

            if (missing)
            {
                Rect warningRect = purposeRect;
                warningRect.y +=
                    EditorGUIUtility.singleLineHeight + Spacing;
                warningRect.height =
                    EditorGUIUtility.singleLineHeight * 2f;
                EditorGUI.HelpBox(
                    warningRect,
                    $"Purpose '{purposeProperty.stringValue}' is not in " +
                    $"catalog '{catalog.name}'.",
                    MessageType.Warning);
            }

            EditorGUI.EndProperty();
        }

        public override float GetPropertyHeight(
            SerializedProperty property,
            GUIContent label)
        {
            SerializedProperty catalogProperty =
                property.FindPropertyRelative("catalog");
            SerializedProperty purposeProperty =
                property.FindPropertyRelative("purposeId");

            if (catalogProperty == null || purposeProperty == null)
            {
                return EditorGUIUtility.singleLineHeight * 2f;
            }

            var catalog = catalogProperty.objectReferenceValue as
                PrivacyConsentCatalog;
            bool missing = catalog != null &&
                !string.IsNullOrWhiteSpace(purposeProperty.stringValue) &&
                FindIndex(catalog.Purposes, purposeProperty.stringValue) < 0;
            float baseHeight =
                EditorGUIUtility.singleLineHeight * 2f + Spacing;
            return missing
                ? baseHeight +
                  EditorGUIUtility.singleLineHeight * 2f + Spacing
                : baseHeight;
        }

        private static int FindIndex(
            IReadOnlyList<PrivacyConsentEntry> purposes,
            string purposeId)
        {
            for (int index = 0; index < purposes.Count; index++)
            {
                if (purposes[index] != null &&
                    string.Equals(
                        purposes[index].Id,
                        purposeId,
                        StringComparison.Ordinal))
                {
                    return index;
                }
            }

            return -1;
        }

        private static GUIContent[] BuildOptions(
            IReadOnlyList<PrivacyConsentEntry> purposes,
            string currentId,
            bool includeMissing,
            bool catalogMissing)
        {
            if (catalogMissing)
            {
                return new[] { new GUIContent("<Assign Catalog>") };
            }

            int extra = includeMissing ? 2 : 1;
            var options = new GUIContent[purposes.Count + extra];
            options[0] = new GUIContent("<None>");

            for (int index = 0; index < purposes.Count; index++)
            {
                string id = purposes[index]?.Id;
                options[index + 1] = new GUIContent(
                    string.IsNullOrWhiteSpace(id)
                        ? "<Invalid Purpose>"
                        : id);
            }

            if (includeMissing)
            {
                options[options.Length - 1] =
                    new GUIContent($"<Missing: {currentId}>");
            }

            return options;
        }
    }
}
