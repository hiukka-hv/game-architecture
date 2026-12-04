using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Inspector.Editor
{
    [CustomPropertyDrawer(typeof(SubclassSelectorAttribute))]
    internal sealed class SubclassSelectorDrawer : PropertyDrawer
    {
        public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
        {
            return EditorGUI.GetPropertyHeight(property, label, true);
        }

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            if (property.propertyType != SerializedPropertyType.ManagedReference)
            {
                EditorGUI.LabelField(position, label.text, "SubclassSelector needs [SerializeReference].");
                return;
            }

            Rect button = new Rect(position.x + EditorGUIUtility.labelWidth, position.y,
                position.width - EditorGUIUtility.labelWidth, EditorGUIUtility.singleLineHeight);
            object value = property.managedReferenceValue;
            string current = value == null ? "<none>" : ObjectNames.NicifyVariableName(value.GetType().Name);
            if (EditorGUI.DropdownButton(button, new GUIContent(current), FocusType.Keyboard))
            {
                ShowMenu(button, property);
            }

            EditorGUI.PropertyField(position, property, label, true);
        }

        internal static Type[] Candidates(Type fieldType)
        {
            return TypeCache.GetTypesDerivedFrom(fieldType)
                .Concat(new[] { fieldType })
                .Where(IsCreatable)
                .OrderBy(type => type.FullName, StringComparer.Ordinal)
                .ToArray();
        }

        private static bool IsCreatable(Type type)
        {
            return !type.IsAbstract && !type.IsInterface && !type.ContainsGenericParameters &&
                !typeof(UnityEngine.Object).IsAssignableFrom(type) &&
                (type.IsValueType || type.GetConstructor(Type.EmptyTypes) != null);
        }

        // Unity stores the declared type as "assembly type".
        private static Type DeclaredType(SerializedProperty property)
        {
            string[] parts = property.managedReferenceFieldTypename.Split(' ');
            return parts.Length == 2 ? Type.GetType(parts[1] + ", " + parts[0]) : null;
        }

        private static void ShowMenu(Rect anchor, SerializedProperty property)
        {
            Type declared = DeclaredType(property);
            if (declared == null)
            {
                return;
            }

            SerializedObject owner = property.serializedObject;
            string path = property.propertyPath;
            GenericMenu menu = new GenericMenu();
            menu.AddItem(new GUIContent("<none>"), property.managedReferenceValue == null,
                () => Assign(owner, path, null));
            foreach (Type type in Candidates(declared))
            {
                Type chosen = type;
                string group = string.IsNullOrEmpty(chosen.Namespace) ? string.Empty : chosen.Namespace + "/";
                menu.AddItem(new GUIContent(group + ObjectNames.NicifyVariableName(chosen.Name)),
                    property.managedReferenceValue?.GetType() == chosen,
                    () => Assign(owner, path, Activator.CreateInstance(chosen)));
            }

            menu.DropDown(anchor);
        }

        private static void Assign(SerializedObject owner, string path, object value)
        {
            owner.Update();
            SerializedProperty property = owner.FindProperty(path);
            if (property == null)
            {
                return;
            }

            property.managedReferenceValue = value;
            property.isExpanded = value != null;
            owner.ApplyModifiedProperties();
        }
    }
}
