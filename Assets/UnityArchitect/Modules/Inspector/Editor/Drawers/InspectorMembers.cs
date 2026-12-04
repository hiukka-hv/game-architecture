using System;
using System.Collections;
using System.Reflection;
using UnityEditor;

namespace UnityArchitect.Platforms.Unity.Inspector.Editor
{
    /// <summary>Finds the managed object that declares a serialized property and reads members from it.</summary>
    internal static class InspectorMembers
    {
        private const BindingFlags Declared = BindingFlags.Instance | BindingFlags.Static |
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

        /// <summary>Returns false when the path no longer resolves, for example while an array shrinks.</summary>
        public static bool TryGetOwner(SerializedProperty property, out object owner)
        {
            owner = property.serializedObject.targetObject;
            string[] segments = property.propertyPath.Replace(".Array.data[", "[").Split('.');
            for (int index = 0; index < segments.Length - 1 && owner != null; index++)
            {
                owner = Step(owner, segments[index]);
            }

            return owner != null;
        }

        /// <summary>Reads a field, property or parameterless method, including inherited private ones.</summary>
        public static bool TryRead(object owner, string member, out object value)
        {
            for (Type type = owner.GetType(); type != null; type = type.BaseType)
            {
                FieldInfo field = type.GetField(member, Declared);
                if (field != null)
                {
                    value = field.GetValue(owner);
                    return true;
                }

                PropertyInfo info = type.GetProperty(member, Declared);
                if (info != null && info.CanRead)
                {
                    value = info.GetValue(owner);
                    return true;
                }

                MethodInfo method = type.GetMethod(member, Declared, null, Type.EmptyTypes, null);
                if (method != null && method.ReturnType != typeof(void))
                {
                    value = method.Invoke(owner, null);
                    return true;
                }
            }

            value = null;
            return false;
        }

        private static object Step(object owner, string segment)
        {
            int bracket = segment.IndexOf('[');
            string name = bracket < 0 ? segment : segment.Substring(0, bracket);
            if (!TryRead(owner, name, out object value) || bracket < 0)
            {
                return value;
            }

            int element = int.Parse(segment.Substring(bracket + 1, segment.Length - bracket - 2));
            return value is IList list && element < list.Count ? list[element] : null;
        }
    }
}
