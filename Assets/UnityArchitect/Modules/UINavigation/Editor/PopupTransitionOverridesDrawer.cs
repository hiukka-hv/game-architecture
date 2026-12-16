using UnityArchitect.Platforms.Unity.UINavigation;
using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.UINavigation.Editor
{
    /// <summary>
    /// Draws one row per popup transition field: a checkbox to override it, then its value. An unticked field shows the
    /// shared config's value, greyed, so the Inspector shows what the popup plays; ticking it starts from that value.
    /// The shared config is the project's only <see cref="PopupTransitionConfig"/> under Assets; with none or several
    /// the stored value is shown.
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

        private static PopupTransitionConfig _shared;
        private static bool _sharedFound;

        static PopupTransitionOverridesDrawer() => EditorApplication.projectChanged += () => _sharedFound = false;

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
            PopupTransitionConfig sharedConfig = Shared();
            SerializedProperty shared = sharedConfig != null
                ? new SerializedObject(sharedConfig).FindProperty("settings")
                : null;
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
                SerializedProperty sharedValue = shared?.FindPropertyRelative(valueName);
                bool wasTicked = toggle.boolValue;
                EditorGUI.PropertyField(new Rect(indented.x, row.y, ToggleWidth, line), toggle, GUIContent.none);
                if (toggle.boolValue && !wasTicked && sharedValue != null)
                {
                    Copy(sharedValue, value);
                }

                float labelWidth = EditorGUIUtility.labelWidth;
                EditorGUIUtility.labelWidth = Mathf.Max(0f, labelWidth - (field.x - position.x));
                using (new EditorGUI.DisabledScope(!toggle.boolValue))
                {
                    EditorGUI.PropertyField(field, toggle.boolValue || sharedValue == null ? value : sharedValue,
                        new GUIContent(value.displayName, value.tooltip));
                }

                EditorGUIUtility.labelWidth = labelWidth;
                EditorGUI.indentLevel = indent;
            }

            EditorGUI.indentLevel--;
        }

        private static PopupTransitionConfig Shared()
        {
            if (!_sharedFound)
            {
                string[] guids = AssetDatabase.FindAssets("t:" + nameof(PopupTransitionConfig), new[] { "Assets" });
                _shared = guids.Length == 1
                    ? AssetDatabase.LoadAssetAtPath<PopupTransitionConfig>(AssetDatabase.GUIDToAssetPath(guids[0]))
                    : null;
                _sharedFound = true;
            }

            return _shared;
        }

        private static void Copy(SerializedProperty from, SerializedProperty to)
        {
            if (to.propertyType == SerializedPropertyType.Enum)
            {
                to.enumValueIndex = from.enumValueIndex;
            }
            else
            {
                to.floatValue = from.floatValue;
            }
        }
    }
}
