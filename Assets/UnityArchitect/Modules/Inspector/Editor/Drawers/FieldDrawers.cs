using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;

namespace UnityArchitect.Platforms.Unity.Inspector.Editor
{
    [CustomPropertyDrawer(typeof(ReadOnlyFieldAttribute))]
    internal sealed class ReadOnlyFieldDrawer : PropertyDrawer
    {
        public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
        {
            return EditorGUI.GetPropertyHeight(property, label, true);
        }

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            using (new EditorGUI.DisabledScope(true))
            {
                EditorGUI.PropertyField(position, property, label, true);
            }
        }
    }

    [CustomPropertyDrawer(typeof(RequiredAttribute))]
    internal sealed class RequiredDrawer : PropertyDrawer
    {
        public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
        {
            float height = EditorGUI.GetPropertyHeight(property, label, true);
            return IsMissing(property)
                ? height + EditorGUIUtility.singleLineHeight + EditorGUIUtility.standardVerticalSpacing
                : height;
        }

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            bool missing = IsMissing(property);
            Rect field = position;
            field.height = EditorGUI.GetPropertyHeight(property, label, true);
            EditorGUI.PropertyField(field, property, label, true);
            if (!missing)
            {
                return;
            }

            Rect note = new Rect(position.x, field.yMax + EditorGUIUtility.standardVerticalSpacing,
                position.width, EditorGUIUtility.singleLineHeight);
            string message = ((RequiredAttribute)attribute).Message ?? label.text + " is required.";
            EditorGUI.LabelField(EditorGUI.IndentedRect(note),
                new GUIContent(message, EditorGUIUtility.IconContent("console.erroricon.sml").image),
                EditorUiStyles.ErrorNote);
        }

        internal static bool IsMissing(SerializedProperty property)
        {
            if (property.hasMultipleDifferentValues)
            {
                return false;
            }

            switch (property.propertyType)
            {
                case SerializedPropertyType.ObjectReference:
                    return property.objectReferenceValue == null;
                case SerializedPropertyType.String:
                    return string.IsNullOrWhiteSpace(property.stringValue);
                case SerializedPropertyType.ManagedReference:
                    return property.managedReferenceValue == null;
                default:
                    return false;
            }
        }
    }

    [CustomPropertyDrawer(typeof(MinMaxRangeAttribute))]
    internal sealed class MinMaxRangeDrawer : PropertyDrawer
    {
        private const float NumberWidth = 52f;

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            bool whole = property.propertyType == SerializedPropertyType.Vector2Int;
            if (!whole && property.propertyType != SerializedPropertyType.Vector2)
            {
                EditorGUI.LabelField(position, label.text, "MinMaxRange needs a Vector2 or Vector2Int.");
                return;
            }

            MinMaxRangeAttribute range = (MinMaxRangeAttribute)attribute;
            Vector2 value = whole ? (Vector2)property.vector2IntValue : property.vector2Value;
            using (new EditorGUI.PropertyScope(position, label, property))
            {
                Rect content = EditorGUI.PrefixLabel(position, label);
                int indent = EditorGUI.indentLevel;
                EditorGUI.indentLevel = 0;
                EditorGUI.BeginChangeCheck();
                Vector2 next = DrawRange(content, value, range);
                if (EditorGUI.EndChangeCheck())
                {
                    Store(property, Clamp(next, range), whole);
                }

                EditorGUI.indentLevel = indent;
            }
        }

        internal static Vector2 Clamp(Vector2 value, MinMaxRangeAttribute range)
        {
            float low = Mathf.Clamp(value.x, range.Minimum, range.Maximum);
            return new Vector2(low, Mathf.Clamp(value.y, low, range.Maximum));
        }

        private static Vector2 DrawRange(Rect content, Vector2 value, MinMaxRangeAttribute range)
        {
            float gap = EditorUiMetrics.InnerSpacing;
            Rect low = new Rect(content.x, content.y, NumberWidth, content.height);
            Rect high = new Rect(content.xMax - NumberWidth, content.y, NumberWidth, content.height);
            Rect slider = Rect.MinMaxRect(low.xMax + gap, content.y, high.x - gap, content.yMax);
            float minimum = EditorGUI.FloatField(low, value.x);
            float maximum = EditorGUI.FloatField(high, value.y);
            EditorGUI.MinMaxSlider(slider, ref minimum, ref maximum, range.Minimum, range.Maximum);
            return new Vector2(minimum, maximum);
        }

        private static void Store(SerializedProperty property, Vector2 value, bool whole)
        {
            if (whole)
            {
                property.vector2IntValue = Vector2Int.RoundToInt(value);
                return;
            }

            property.vector2Value = value;
        }
    }

    [CustomPropertyDrawer(typeof(TitleAttribute))]
    internal sealed class TitleDrawer : DecoratorDrawer
    {
        public override float GetHeight()
        {
            TitleAttribute title = (TitleAttribute)attribute;
            float lines = string.IsNullOrEmpty(title.Description) ? 1f : 2f;
            return EditorUiMetrics.SectionSpacing + lines * EditorGUIUtility.singleLineHeight + EditorUiMetrics.InlineSpacing;
        }

        public override void OnGUI(Rect position)
        {
            TitleAttribute title = (TitleAttribute)attribute;
            Rect line = new Rect(position.x, position.y + EditorUiMetrics.SectionSpacing,
                position.width, EditorGUIUtility.singleLineHeight);
            EditorGUI.LabelField(line, title.Title, EditorUiStyles.SectionTitle);
            if (!string.IsNullOrEmpty(title.Description))
            {
                line.y += line.height;
                EditorGUI.LabelField(line, title.Description, EditorStyles.miniLabel);
            }
        }
    }
}
