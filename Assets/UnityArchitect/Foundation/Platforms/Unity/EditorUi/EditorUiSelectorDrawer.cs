using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.EditorUi
{
    /// <summary>
    /// Base for drawers that pick a string ID from a list. It owns the shared frame: label and selector layout, the
    /// state colour, the warning under the field, height, and the guard while authoring is busy. Derived drawers
    /// describe the current value and open their own picker. Main thread only.
    /// </summary>
    public abstract class EditorUiSelectorDrawer : PropertyDrawer
    {
        private static readonly GUIContent SelectorContent = new GUIContent();
        private static readonly GUIContent MessageContent = new GUIContent();
        private static readonly GUIContent SchemaContent = new GUIContent();

        /// <summary>What the selector shows for the current value.</summary>
        protected readonly struct Selection
        {
            public Selection(string value, EditorUiProperty.SelectorState state, string tooltip = null,
                string warning = null, bool canOpen = true)
            {
                Value = value;
                State = state;
                Tooltip = tooltip;
                Warning = warning;
                CanOpen = canOpen;
            }

            public string Value { get; }
            public EditorUiProperty.SelectorState State { get; }
            public string Tooltip { get; }
            public string Warning { get; }
            public bool CanOpen { get; }
        }

        /// <summary>Text shown while no value is chosen, such as "Select Resource…".</summary>
        protected abstract string Placeholder { get; }

        /// <summary>Text shown when the attribute sits on a field it cannot draw.</summary>
        protected abstract string SchemaError { get; }

        protected virtual bool Supports(SerializedProperty property)
        {
            return property.propertyType == SerializedPropertyType.String;
        }

        /// <summary>True when a line above the field holds Editor-only context, such as which config lists the IDs.</summary>
        protected virtual bool HasContextRow => false;

        protected virtual void DrawContextRow(Rect row)
        {
        }

        protected abstract Selection Describe(SerializedProperty property);

        protected abstract void ShowPicker(SerializedProperty property, Rect anchor, string currentValue);

        public sealed override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            using (new EditorGUI.PropertyScope(position, label, property))
            {
                if (HasContextRow && Supports(property))
                {
                    Rect row = new Rect(position.x, position.y, position.width, EditorGUIUtility.singleLineHeight);
                    using (EditorUiProperty.AuthoringBusyScope())
                    {
                        DrawContextRow(row);
                    }

                    position.y += ContextRowHeight;
                    position.height -= ContextRowHeight;
                }

                using (EditorUiProperty.ContentScope scope = new EditorUiProperty.ContentScope(position))
                {
                    Draw(scope.Position, property, label);
                }
            }
        }

        public sealed override float GetPropertyHeight(SerializedProperty property, GUIContent label)
        {
            float width = EditorUiProperty.GetCurrentContentWidth();
            if (!Supports(property))
            {
                SchemaContent.text = SchemaError;
                return EditorUiProperty.GetHelpBoxHeight(SchemaContent, width);
            }

            return (HasContextRow ? ContextRowHeight : 0f) + EditorUiProperty.GetHeight(width,
                EditorGUIUtility.singleLineHeight, EditorUiProperty.GetLabelWidth(label), false, 0f,
                MessageHeight(Describe(property).Warning, width));
        }

        private static float ContextRowHeight =>
            EditorGUIUtility.singleLineHeight + EditorGUIUtility.standardVerticalSpacing;

        private void Draw(Rect position, SerializedProperty property, GUIContent label)
        {
            if (!Supports(property))
            {
                EditorGUI.HelpBox(position, SchemaError, MessageType.Error);
                return;
            }

            Selection selection = Describe(property);
            EditorUiProperty.Layout layout = EditorUiProperty.CalculateLayout(position, EditorGUIUtility.singleLineHeight,
                EditorUiProperty.GetLabelWidth(label), false, 0f, MessageHeight(selection.Warning, position.width));
            if (layout.Label.width > 0f)
            {
                EditorGUI.LabelField(layout.Label, label);
            }

            GUIContent content = EditorUiProperty.UpdateSelectorContent(
                SelectorContent, selection.Value, Placeholder, selection.State, selection.Tooltip);
            using (EditorUiProperty.AuthoringBusyScope())
            {
                if (EditorUiProperty.DrawSelector(layout.Control, content, selection.State, selection.CanOpen))
                {
                    ShowPicker(property, layout.Control, selection.Value);
                }
            }

            if (!string.IsNullOrEmpty(selection.Warning))
            {
                EditorGUI.HelpBox(layout.Message, selection.Warning, MessageType.Warning);
            }
        }

        private static float MessageHeight(string warning, float width)
        {
            if (string.IsNullOrEmpty(warning))
            {
                return 0f;
            }

            MessageContent.text = warning;
            return EditorUiProperty.GetHelpBoxHeight(MessageContent, width);
        }
    }
}
