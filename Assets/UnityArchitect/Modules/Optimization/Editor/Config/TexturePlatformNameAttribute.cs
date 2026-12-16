using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Optimization.Editor
{
    /// <summary>Marks a string field that holds a texture importer platform name, such as Android or iPhone.</summary>
    [AttributeUsage(AttributeTargets.Field)]
    public sealed class TexturePlatformNameAttribute : PropertyAttribute
    {
    }

    /// <summary>Draws a texture platform name as a popup of the importer platform names Unity knows.</summary>
    [CustomPropertyDrawer(typeof(TexturePlatformNameAttribute))]
    internal sealed class TexturePlatformNameDrawer : PropertyDrawer
    {
        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            if (property.propertyType != SerializedPropertyType.String)
            {
                EditorGUI.PropertyField(position, property, label);
                return;
            }

            var names = new List<string>(OptimizationPlatformResolver.GetKnownImporterPlatformNames());
            int index = names.IndexOf(property.stringValue);
            if (index < 0)
            {
                // Keep an unknown stored value visible so it can be seen and replaced.
                names.Insert(0, property.stringValue + " (unknown)");
                index = 0;
            }

            EditorGUI.BeginProperty(position, label, property);
            int selected = EditorGUI.Popup(position, label.text, index, names.ToArray());
            if (selected != index)
            {
                property.stringValue = names[selected];
            }

            EditorGUI.EndProperty();
        }
    }
}
