using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Game.Editor
{
    /// <summary>
    /// Base of the drawers that let a string field pick one id from a list: a currency, a style, a tracking
    /// placement. A subclass says where the ids come from; a stored id the list no longer has stays selected and
    /// is marked, never silently replaced. Editor only, main thread.
    /// </summary>
    public abstract class IdListPropertyDrawer : PropertyDrawer
    {
        /// <summary>The ids to offer for <paramref name="property"/>; never null.</summary>
        protected abstract string[] GetIds(SerializedProperty property);

        /// <summary>Where the ids come from, shown next to a stored id that is not in the list.</summary>
        protected abstract string SourceName { get; }

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            if (property.propertyType != SerializedPropertyType.String)
            {
                EditorGUI.LabelField(position, label.text, GetType().Name + " needs a string.");
                return;
            }

            using (new EditorGUI.PropertyScope(position, label, property))
            {
                string[] ids = GetIds(property) ?? Array.Empty<string>();
                string current = property.stringValue;
                int selected = Array.IndexOf(ids, current);
                GUIContent[] options = ids.Select(id => new GUIContent(id)).ToArray();
                if (selected < 0)
                {
                    string shown = string.IsNullOrEmpty(current) ? "<none>" : $"{current} (not in {SourceName})";
                    options = new[] { new GUIContent(shown) }.Concat(options).ToArray();
                }

                EditorGUI.BeginChangeCheck();
                int next = EditorGUI.Popup(position, label, Mathf.Max(0, selected), options);
                if (EditorGUI.EndChangeCheck())
                {
                    int index = selected < 0 ? next - 1 : next;
                    if (index >= 0)
                    {
                        property.stringValue = ids[index];
                    }
                }
            }
        }
    }
}
