using UnityArchitect.Platforms.Unity.UINavigation;
using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.UINavigation.Editor
{
    /// <summary>
    /// Draws one row per popup transition field: a checkbox to override it, then its value, greyed while it follows
    /// the shared config.
    /// </summary>
    [CustomPropertyDrawer(typeof(PopupTransitionOverrides))]
    internal sealed class PopupTransitionOverridesDrawer : PropertyDrawer
    {
        private static readonly (string Toggle, string Value)[] Rows =
        {
            ("overrideStyle", "style"),
            ("overrideEnterDuration", "enterDuration"),
            ("overrideExitDuration", "exitDuration"),
            ("overrideFadeDuration", "fadeDuration"),
            ("overrideStartScale", "startScale"),
            ("overrideOvershoot", "overshoot"),
            ("overrideExitScale", "exitScale"),
        };

        private const float ToggleWidth = 18f;

        public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
        {
            float line = EditorGUIUtility.singleLineHeight + EditorGUIUtility.standardVerticalSpacing;
            return property.isExpanded ? line * (Rows.Length + 1) : line;
        }

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            float line = EditorGUIUtility.singleLineHeight;
            float step = line + EditorGUIUtility.standardVerticalSpacing;
            var row = new Rect(position.x, position.y, position.width, line);
            property.isExpanded = EditorGUI.Foldout(row, property.isExpanded,
                new GUIContent(label.text, "Ticked fields are this popup's own; the rest follow the shared config."), true);
            if (!property.isExpanded)
            {
                return;
            }

            SerializedProperty values = property.FindPropertyRelative("values");
            EditorGUI.indentLevel++;
            foreach ((string toggleName, string valueName) in Rows)
            {
                row.y += step;
                SerializedProperty toggle = property.FindPropertyRelative(toggleName);
                SerializedProperty value = values.FindPropertyRelative(valueName);
                Rect indented = EditorGUI.IndentedRect(row);
                var field = new Rect(indented.x + ToggleWidth + 2f, row.y, indented.width - ToggleWidth - 2f, line);
                int indent = EditorGUI.indentLevel;
                // The rects are already indented; drawing at indent 0 keeps the checkbox off the field label.
                EditorGUI.indentLevel = 0;
                EditorGUI.PropertyField(new Rect(indented.x, row.y, ToggleWidth, line), toggle, GUIContent.none);
                float labelWidth = EditorGUIUtility.labelWidth;
                EditorGUIUtility.labelWidth = Mathf.Max(0f, labelWidth - (field.x - position.x));
                using (new EditorGUI.DisabledScope(!toggle.boolValue))
                {
                    EditorGUI.PropertyField(field, value);
                }

                EditorGUIUtility.labelWidth = labelWidth;
                EditorGUI.indentLevel = indent;
            }

            EditorGUI.indentLevel--;
        }
    }
}
