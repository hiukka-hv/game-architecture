using System;
using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Events.Editor
{
    [CustomPropertyDrawer(typeof(ScriptableReferenceBase), true)]
    internal sealed class ScriptableReferenceDrawer : PropertyDrawer
    {
        private const float ModeWidth = 82f;
        private const float CreateButtonWidth = 58f;
        private const float VerticalSpacing = 2f;

        public override void OnGUI(
            Rect position,
            SerializedProperty property,
            GUIContent label)
        {
            EditorGUI.BeginProperty(position, label, property);

            Rect content = EditorGUI.PrefixLabel(position, label);
            SerializedProperty mode =
                property.FindPropertyRelative("mode");
            SerializedProperty constant =
                property.FindPropertyRelative("constantValue");
            SerializedProperty variable =
                property.FindPropertyRelative("variable");

            if (mode == null || constant == null || variable == null)
            {
                EditorGUI.LabelField(
                    content,
                    "Invalid Scriptable Reference serialization.");
                EditorGUI.EndProperty();
                return;
            }

            Rect modeRect = new Rect(
                content.x,
                content.y,
                ModeWidth,
                content.height);
            Rect valueRect = new Rect(
                modeRect.xMax + 4f,
                content.y,
                Mathf.Max(0f, content.width - ModeWidth - 4f),
                content.height);

            EditorGUI.PropertyField(
                modeRect,
                mode,
                GUIContent.none);

            bool useVariable =
                mode.enumValueIndex ==
                (int)ScriptableReferenceMode.Variable;
            if (useVariable)
            {
                DrawVariableField(valueRect, variable);
            }
            else
            {
                EditorGUI.PropertyField(
                    valueRect,
                    constant,
                    GUIContent.none,
                    true);
            }

            if (useVariable &&
                variable.objectReferenceValue == null)
            {
                Rect helpRect = new Rect(
                    position.x,
                    position.y +
                    EditorGUIUtility.singleLineHeight +
                    VerticalSpacing,
                    position.width,
                    EditorGUIUtility.singleLineHeight);
                EditorGUI.HelpBox(
                    helpRect,
                    "Variable asset is required.",
                    MessageType.Error);
            }

            EditorGUI.EndProperty();
        }

        public override float GetPropertyHeight(
            SerializedProperty property,
            GUIContent label)
        {
            SerializedProperty mode =
                property.FindPropertyRelative("mode");
            SerializedProperty value =
                mode != null &&
                mode.enumValueIndex ==
                (int)ScriptableReferenceMode.Variable
                    ? property.FindPropertyRelative("variable")
                    : property.FindPropertyRelative("constantValue");

            float height = value == null
                ? EditorGUIUtility.singleLineHeight
                : EditorGUI.GetPropertyHeight(value, true);

            if (mode != null &&
                mode.enumValueIndex ==
                (int)ScriptableReferenceMode.Variable &&
                value != null &&
                value.objectReferenceValue == null)
            {
                height += VerticalSpacing +
                          EditorGUIUtility.singleLineHeight;
            }

            return height;
        }

        private void DrawVariableField(
            Rect position,
            SerializedProperty variable)
        {
            bool showCreate = variable.objectReferenceValue == null;
            Rect fieldRect = position;

            if (showCreate)
            {
                fieldRect.width = Mathf.Max(
                    0f,
                    position.width - CreateButtonWidth - 4f);
            }

            EditorGUI.PropertyField(
                fieldRect,
                variable,
                GUIContent.none,
                true);

            if (!showCreate)
            {
                return;
            }

            Type variableType =
                ScriptableAssetCreationUtility.
                    ResolveReferenceVariableType(fieldInfo.FieldType);
            bool canCreate =
                ScriptableAssetCreationUtility.CanMutate(variable) &&
                ScriptableAssetCreationUtility.HasCreatableType(
                    variableType);
            Rect buttonRect = new Rect(
                fieldRect.xMax + 4f,
                position.y,
                CreateButtonWidth,
                EditorGUIUtility.singleLineHeight);

            using (new EditorGUI.DisabledScope(!canCreate))
            {
                if (GUI.Button(buttonRect, "Create"))
                {
                    ScriptableAssetCreationUtility.ShowCreateWorkflow(
                        variable,
                        variableType);
                }
            }
        }
    }
}
