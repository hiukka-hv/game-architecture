using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace UnityArchitect.Platforms.Unity.Automation.Editor
{
    public static class UnityAutomationPropertyWriter
    {
        public static string Write(SerializedObject target, IReadOnlyList<UnityAutomationPropertyValue> values,
            Func<string, string, Object> findLocal = null)
        {
            foreach (UnityAutomationPropertyValue value in values ?? Array.Empty<UnityAutomationPropertyValue>())
            {
                string problem = WriteOne(target, value, findLocal);
                if (problem != null)
                {
                    return problem;
                }
            }

            return null;
        }

        public static string Describe(SerializedProperty property)
        {
            if (property.isArray && property.propertyType != SerializedPropertyType.String)
            {
                return $"{property.arraySize} items";
            }

            switch (property.propertyType)
            {
                case SerializedPropertyType.Integer: return property.longValue.ToString(CultureInfo.InvariantCulture);
                case SerializedPropertyType.LayerMask: return property.intValue.ToString(CultureInfo.InvariantCulture);
                case SerializedPropertyType.Boolean: return property.boolValue ? "true" : "false";
                case SerializedPropertyType.Float: return Join((float)property.doubleValue);
                case SerializedPropertyType.String: return property.stringValue;
                case SerializedPropertyType.Enum: return EnumName(property);
                case SerializedPropertyType.Color: return "#" + ColorUtility.ToHtmlStringRGBA(property.colorValue);
                case SerializedPropertyType.Vector2: return Join(property.vector2Value.x, property.vector2Value.y);
                case SerializedPropertyType.Vector3: return Describe(property.vector3Value);
                case SerializedPropertyType.Vector4: return Describe(property.vector4Value);
                case SerializedPropertyType.Rect: return Describe(property.rectValue);
                case SerializedPropertyType.ObjectReference: return Describe(property.objectReferenceValue);
                default: return property.propertyType.ToString();
            }
        }

        private static string WriteOne(SerializedObject target, UnityAutomationPropertyValue value,
            Func<string, string, Object> findLocal)
        {
            if (value == null || string.IsNullOrEmpty(value.property))
            {
                return "Each value needs a property.";
            }

            bool hasReference = !string.IsNullOrEmpty(value.reference);
            if (hasReference && !string.IsNullOrEmpty(value.value))
            {
                return $"{value.property}: give a value or a reference, not both.";
            }

            SerializedProperty property = target.FindProperty(value.property);
            if (property == null)
            {
                return $"{value.property}: '{target.targetObject.GetType().Name}' has no such serialized field.";
            }

            bool isList = property.isArray && property.propertyType != SerializedPropertyType.String;
            if (value.append != isList)
            {
                return value.append
                    ? $"{value.property}: append needs a list."
                    : $"{value.property}: is a list; give append, or an element such as " +
                      $"{value.property}.Array.data[0].";
            }

            if (value.append)
            {
                property.arraySize++;
                property = property.GetArrayElementAtIndex(property.arraySize - 1);
            }

            string problem = hasReference
                ? WriteReference(property, value.reference, findLocal)
                : WriteValue(property, value.value ?? string.Empty);
            return problem == null ? null : $"{value.property}: {problem}";
        }

        private static string WriteValue(SerializedProperty property, string text)
        {
            switch (property.propertyType)
            {
                case SerializedPropertyType.Integer:
                case SerializedPropertyType.LayerMask:
                case SerializedPropertyType.Boolean:
                case SerializedPropertyType.Float:
                    return WriteScalar(property, text);
                case SerializedPropertyType.String:
                    return Set(() => property.stringValue = text);
                case SerializedPropertyType.Enum:
                    return WriteEnum(property, text);
                case SerializedPropertyType.Color:
                    return ColorUtility.TryParseHtmlString(text, out Color color)
                        ? Set(() => property.colorValue = color)
                        : NotA("color such as #FFFFFFFF", text);
                case SerializedPropertyType.ObjectReference:
                    return text.Length == 0 || text == "null"
                        ? Set(() => property.objectReferenceValue = null)
                        : "a reference field takes 'reference', or the value null to clear it.";
                default:
                    return WriteVector(property, text);
            }
        }

        private static string WriteScalar(SerializedProperty property, string text)
        {
            if (property.propertyType == SerializedPropertyType.Boolean)
            {
                return bool.TryParse(text, out bool flag)
                    ? Set(() => property.boolValue = flag)
                    : NotA("true or false", text);
            }

            if (property.propertyType == SerializedPropertyType.Float)
            {
                return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double real)
                    ? Set(() => property.doubleValue = real)
                    : NotA("number", text);
            }

            if (!long.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out long number))
            {
                return NotA("whole number", text);
            }

            return property.propertyType == SerializedPropertyType.LayerMask
                ? Set(() => property.intValue = (int)number)
                : Set(() => property.longValue = number);
        }

        private static string WriteVector(SerializedProperty property, string text)
        {
            float[] parts = ParseFloats(text);
            switch (property.propertyType)
            {
                case SerializedPropertyType.Vector2 when parts?.Length == 2:
                    return Set(() => property.vector2Value = new Vector2(parts[0], parts[1]));
                case SerializedPropertyType.Vector3 when parts?.Length == 3:
                    return Set(() => property.vector3Value = new Vector3(parts[0], parts[1], parts[2]));
                case SerializedPropertyType.Vector4 when parts?.Length == 4:
                    return Set(() => property.vector4Value = new Vector4(parts[0], parts[1], parts[2], parts[3]));
                case SerializedPropertyType.Rect when parts?.Length == 4:
                    return Set(() => property.rectValue = new Rect(parts[0], parts[1], parts[2], parts[3]));
                case SerializedPropertyType.Vector2:
                case SerializedPropertyType.Vector3:
                case SerializedPropertyType.Vector4:
                case SerializedPropertyType.Rect:
                    return NotA("list of numbers such as 0,0.5", text);
                default:
                    return $"fields of type {property.propertyType} are not supported yet.";
            }
        }

        private static string WriteEnum(SerializedProperty property, string text)
        {
            int index = Array.IndexOf(property.enumNames, text);
            if (index < 0)
            {
                return $"'{text}' is not one of {string.Join(", ", property.enumNames)}.";
            }

            property.enumValueIndex = index;
            return null;
        }

        private static string WriteReference(SerializedProperty property, string reference,
            Func<string, string, Object> findLocal)
        {
            if (property.propertyType != SerializedPropertyType.ObjectReference)
            {
                return "only a reference field takes 'reference'.";
            }

            string typeName = ExpectedTypeName(property);
            bool isAsset = reference.StartsWith("Assets/", StringComparison.Ordinal) ||
                           reference.StartsWith("Packages/", StringComparison.Ordinal);
            if (!isAsset && findLocal == null)
            {
                return $"'{reference}' is not an asset path.";
            }

            Object found = isAsset ? FindAsset(reference, typeName) : findLocal(reference, typeName);
            if (found == null)
            {
                return $"no {typeName} at '{reference}'.";
            }

            property.objectReferenceValue = found;
            return property.objectReferenceValue == found
                ? null
                : $"'{reference}' is a {found.GetType().Name}; the field takes {typeName}.";
        }

        private static Object FindAsset(string path, string typeName)
        {
            Object main = AssetDatabase.LoadMainAssetAtPath(path);
            if (main != null && IsKind(main.GetType(), typeName))
            {
                return main;
            }

            return AssetDatabase.LoadAllAssetsAtPath(path).FirstOrDefault(asset =>
                asset != null && IsKind(asset.GetType(), typeName));
        }

        private static bool IsKind(Type type, string typeName)
        {
            for (Type current = type; current != null; current = current.BaseType)
            {
                if (current.Name == typeName)
                {
                    return true;
                }
            }

            return false;
        }

        private static string ExpectedTypeName(SerializedProperty property)
        {
            string type = property.type;
            int start = type.IndexOf('$');
            return start >= 0 && type.EndsWith(">", StringComparison.Ordinal)
                ? type.Substring(start + 1, type.Length - start - 2)
                : nameof(Object);
        }

        private static string EnumName(SerializedProperty property)
        {
            int index = property.enumValueIndex;
            return index >= 0 && index < property.enumNames.Length
                ? property.enumNames[index]
                : property.intValue.ToString(CultureInfo.InvariantCulture);
        }

        private static string Describe(Object value) => value == null ? "null"
            : AssetDatabase.Contains(value) ? AssetDatabase.GetAssetPath(value) : value.name;

        private static string Describe(Vector3 value) => Join(value.x, value.y, value.z);

        private static string Describe(Vector4 value) => Join(value.x, value.y, value.z, value.w);

        private static string Describe(Rect value) => Join(value.x, value.y, value.width, value.height);

        private static string Join(params float[] parts) =>
            string.Join(",", parts.Select(part => part.ToString("R", CultureInfo.InvariantCulture)));

        private static float[] ParseFloats(string text)
        {
            string[] parts = text.Split(',');
            var parsed = new float[parts.Length];
            for (int index = 0; index < parts.Length; index++)
            {
                if (!float.TryParse(parts[index].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture,
                        out parsed[index]))
                {
                    return null;
                }
            }

            return parsed;
        }

        private static string Set(Action write)
        {
            write();
            return null;
        }

        private static string NotA(string kind, string text) => $"'{text}' is not a {kind}.";
    }
}
