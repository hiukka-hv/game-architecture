using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Inspector.Editor
{
    [CustomPropertyDrawer(typeof(TagSelectorAttribute))]
    internal sealed class TagSelectorDrawer : PropertyDrawer
    {
        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            if (property.propertyType != SerializedPropertyType.String)
            {
                EditorGUI.LabelField(position, label.text, "TagSelector needs a string.");
                return;
            }

            using (new EditorGUI.PropertyScope(position, label, property))
            {
                EditorGUI.BeginChangeCheck();
                string next = EditorGUI.TagField(position, label, property.stringValue);
                if (EditorGUI.EndChangeCheck())
                {
                    property.stringValue = next;
                }
            }
        }
    }

    [CustomPropertyDrawer(typeof(LayerSelectorAttribute))]
    internal sealed class LayerSelectorDrawer : PropertyDrawer
    {
        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            if (property.propertyType != SerializedPropertyType.Integer)
            {
                EditorGUI.LabelField(position, label.text, "LayerSelector needs an int.");
                return;
            }

            using (new EditorGUI.PropertyScope(position, label, property))
            {
                EditorGUI.BeginChangeCheck();
                int next = EditorGUI.LayerField(position, label, property.intValue);
                if (EditorGUI.EndChangeCheck())
                {
                    property.intValue = next;
                }
            }
        }
    }

    [CustomPropertyDrawer(typeof(SceneNameAttribute))]
    internal sealed class SceneNameDrawer : PropertyDrawer
    {
        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            if (property.propertyType != SerializedPropertyType.String)
            {
                EditorGUI.LabelField(position, label.text, "SceneName needs a string.");
                return;
            }

            string[] names = EditorBuildSettings.scenes
                .Select(scene => Path.GetFileNameWithoutExtension(scene.path))
                .Where(name => !string.IsNullOrEmpty(name))
                .ToArray();
            using (new EditorGUI.PropertyScope(position, label, property))
            {
                DrawPopup(position, property, label, names);
            }
        }

        // A stored name that is not in Build Settings stays selected and is marked, never silently replaced.
        private static void DrawPopup(Rect position, SerializedProperty property, GUIContent label, string[] names)
        {
            string current = property.stringValue;
            int selected = Array.IndexOf(names, current);
            GUIContent[] options = names.Select(name => new GUIContent(name)).ToArray();
            if (selected < 0)
            {
                string shown = string.IsNullOrEmpty(current) ? "<none>" : current + " (not in Build Settings)";
                options = new[] { new GUIContent(shown) }.Concat(options).ToArray();
            }

            EditorGUI.BeginChangeCheck();
            int next = EditorGUI.Popup(position, label, Mathf.Max(0, selected), options);
            if (EditorGUI.EndChangeCheck())
            {
                int offset = selected < 0 ? 1 : 0;
                if (next >= offset)
                {
                    property.stringValue = names[next - offset];
                }
            }
        }
    }
}
