using System;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;
using UnityArchitect.Systems.Save;

namespace UnityArchitect.Platforms.Unity.Save.Editor
{
    [CustomPropertyDrawer(typeof(SaveKeyAttribute))]
    public sealed class SaveKeyPropertyDrawer : PropertyDrawer
    {
        private const float ButtonWidth = 72f;
        private const float Spacing = 4f;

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
                    "SaveKey can only be used on a string field.",
                    MessageType.Error);
                EditorGUI.EndProperty();
                return;
            }

            Rect fieldRow = position;
            fieldRow.height = EditorGUIUtility.singleLineHeight;
            bool showGenerate =
                !property.hasMultipleDifferentValues &&
                property.serializedObject.targetObjects.Length == 1 &&
                string.IsNullOrWhiteSpace(property.stringValue);
            Rect fieldRect = fieldRow;

            if (showGenerate)
            {
                fieldRect.width = Mathf.Max(
                    0f,
                    fieldRow.width - ButtonWidth - Spacing);
            }

            EditorGUI.PropertyField(fieldRect, property, label);

            if (showGenerate)
            {
                Rect buttonRect = new Rect(
                    fieldRect.xMax + Spacing,
                    fieldRow.y,
                    ButtonWidth,
                    EditorGUIUtility.singleLineHeight);
                bool isEditorBusy =
                    EditorApplication.isPlayingOrWillChangePlaymode ||
                    EditorApplication.isCompiling ||
                    EditorApplication.isUpdating;

                using (new EditorGUI.DisabledScope(isEditorBusy))
                {
                    if (GUI.Button(buttonRect, "Generate"))
                    {
                        UnityEngine.Object target =
                            property.serializedObject.targetObject;
                        string key = SaveKeyGenerator.Generate(
                            target.name);
                        SaveKeyValidator.Validate(key);
                        property.stringValue = key;
                        property.serializedObject.ApplyModifiedProperties();
                        EditorUtility.SetDirty(target);
                        GUI.changed = true;
                        InternalEditorUtility.RepaintAllViews();
                    }
                }
            }

            if (TryGetValidationError(property, out string error))
            {
                Rect warningRect = position;
                warningRect.y +=
                    EditorGUIUtility.singleLineHeight + Spacing;
                warningRect.height =
                    EditorGUIUtility.singleLineHeight * 2f;
                EditorGUI.HelpBox(
                    warningRect,
                    error,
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

            return TryGetValidationError(property, out _)
                ? EditorGUIUtility.singleLineHeight * 3f + Spacing
                : EditorGUIUtility.singleLineHeight;
        }

        private static bool TryGetValidationError(
            SerializedProperty property,
            out string error)
        {
            error = null;
            if (property.propertyType != SerializedPropertyType.String ||
                property.hasMultipleDifferentValues ||
                string.IsNullOrWhiteSpace(property.stringValue))
            {
                return false;
            }

            try
            {
                SaveKeyValidator.Validate(property.stringValue);
                return false;
            }
            catch (ArgumentException exception)
            {
                error = exception.Message;
                return true;
            }
        }
    }
}
