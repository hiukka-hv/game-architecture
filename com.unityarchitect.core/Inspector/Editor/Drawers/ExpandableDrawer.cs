using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;

namespace UnityArchitect.Platforms.Unity.Inspector.Editor
{
    [CustomPropertyDrawer(typeof(ExpandableAttribute))]
    internal sealed class ExpandableDrawer : PropertyDrawer
    {
        // Referenced assets can point at each other; nesting stops here instead of recursing forever.
        private const int MaximumDepth = 3;
        private static int _depth;

        public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
        {
            float height = EditorGUIUtility.singleLineHeight;
            if (!CanExpand(property) || !property.isExpanded)
            {
                return height;
            }

            using (SerializedObject nested = new SerializedObject(property.objectReferenceValue))
            {
                Walk(nested, child => height += EditorGUI.GetPropertyHeight(child, true) +
                    EditorGUIUtility.standardVerticalSpacing);
            }

            return height + 2f * EditorUiMetrics.InnerSpacing;
        }

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            Rect line = new Rect(position.x, position.y, position.width, EditorGUIUtility.singleLineHeight);
            EditorGUI.PropertyField(line, property, label);
            if (!CanExpand(property))
            {
                return;
            }

            Rect foldout = new Rect(line.x, line.y, EditorGUIUtility.labelWidth, line.height);
            property.isExpanded = EditorGUI.Foldout(foldout, property.isExpanded, GUIContent.none, true);
            if (property.isExpanded)
            {
                DrawNested(position, line, property.objectReferenceValue);
            }
        }

        private static bool CanExpand(SerializedProperty property)
        {
            return property.propertyType == SerializedPropertyType.ObjectReference &&
                property.objectReferenceValue is ScriptableObject &&
                !property.hasMultipleDifferentValues && _depth < MaximumDepth;
        }

        private static void DrawNested(Rect position, Rect line, Object target)
        {
            Rect box = Rect.MinMaxRect(position.x, line.yMax + EditorGUIUtility.standardVerticalSpacing,
                position.xMax, position.yMax);
            GUI.Box(box, GUIContent.none, EditorStyles.helpBox);
            float y = box.y + EditorUiMetrics.InnerSpacing;
            _depth++;
            EditorGUI.indentLevel++;
            try
            {
                using (SerializedObject nested = new SerializedObject(target))
                {
                    Walk(nested, child =>
                    {
                        float height = EditorGUI.GetPropertyHeight(child, true);
                        Rect row = new Rect(box.x, y, box.width - EditorUiMetrics.InnerSpacing, height);
                        EditorGUI.PropertyField(row, child, true);
                        y += height + EditorGUIUtility.standardVerticalSpacing;
                    });
                    nested.ApplyModifiedProperties();
                }
            }
            finally
            {
                EditorGUI.indentLevel--;
                _depth--;
            }
        }

        private static void Walk(SerializedObject nested, System.Action<SerializedProperty> visit)
        {
            SerializedProperty child = nested.GetIterator();
            for (bool enter = true; child.NextVisible(enter); enter = false)
            {
                if (child.propertyPath != "m_Script")
                {
                    visit(child);
                }
            }
        }
    }
}
