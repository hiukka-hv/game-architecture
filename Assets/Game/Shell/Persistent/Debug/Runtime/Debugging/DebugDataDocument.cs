using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;

namespace Game.Debugging
{
    // Only detached, explicitly supplied DTOs are traversed. Never scan runtime services or Unity objects.
    internal sealed class DebugDataDocument
    {
        private const int MaxDepth = 16;
        private const int MaxNodes = 4096;
        private const int MaxItems = 512;
        private const int MaxTextLength = 65536;
        private readonly object _value;
        private readonly Type _type;
        private readonly IReadOnlyList<DebugDataField> _fields;

        public DebugDataDocument(object value)
        {
            if (value == null)
            {
                throw new ArgumentNullException(nameof(value));
            }
            _type = value.GetType();
            List<DebugDataField> fields = new List<DebugDataField>();
            int nodes = 0;
            _value = Copy(value, _type, string.Empty, 0, fields, ref nodes);
            _fields = fields.AsReadOnly();
        }

        public IReadOnlyList<DebugDataField> Fields => _fields;

        public TValue ToValue<TValue>()
        {
            if (_type != typeof(TValue))
            {
                throw new ArgumentException("The draft data type does not match its owner.");
            }
            int nodes = 0;
            return (TValue)Copy(_value, _type, string.Empty, 0, null, ref nodes);
        }

        public DebugDataDocument SetValue(string path, string text)
        {
            return Change(path, (value, type) => Parse(text, type));
        }

        public DebugDataDocument AddItem(string path)
        {
            return Change(path, (value, type) =>
            {
                Type element = ElementType(type);
                if (element == null)
                {
                    if (value != null || IsScalar(type))
                    {
                        throw new ArgumentException("Select a list or an empty object.");
                    }
                    return Activator.CreateInstance(type, true);
                }
                IList source = value as IList;
                int count = source?.Count ?? 0;
                if (count >= MaxItems)
                {
                    throw new ArgumentException("The list limit is 512 items.");
                }
                IList result = CreateList(type, element, count + 1);
                for (int index = 0; index < count; index++)
                {
                    Put(result, type, index, source[index]);
                }
                object item = element == typeof(string) ? string.Empty :
                    Activator.CreateInstance(element, true);
                Put(result, type, count, item);
                return result;
            });
        }

        public DebugDataDocument RemoveItem(string path)
        {
            int separator = path.LastIndexOf('/');
            if (separator < 0 || !int.TryParse(path.Substring(separator + 1), out int selected))
            {
                throw new ArgumentException("Select a list item to remove.");
            }
            return Change(path.Substring(0, separator), (value, type) =>
            {
                Type element = ElementType(type);
                IList source = value as IList;
                if (element == null || source == null || selected < 0 || selected >= source.Count)
                {
                    throw new ArgumentException("The list item no longer exists.");
                }
                IList result = CreateList(type, element, source.Count - 1);
                int next = 0;
                for (int index = 0; index < source.Count; index++)
                {
                    if (index != selected)
                    {
                        Put(result, type, next++, source[index]);
                    }
                }
                return result;
            });
        }

        private DebugDataDocument Change(string path, Func<object, Type, object> change)
        {
            bool found = false;
            foreach (DebugDataField field in _fields)
            {
                found |= field.Name == path;
            }
            if (!found)
            {
                throw new ArgumentException("Select an existing field.");
            }
            int nodes = 0;
            object root = Copy(_value, _type, string.Empty, 0, null, ref nodes);
            root = Replace(root, _type, path.Split('/'), 0, change);
            return new DebugDataDocument(root);
        }

        private static object Replace(
            object value, Type type, string[] path, int offset, Func<object, Type, object> change)
        {
            if (offset == path.Length)
            {
                return change(value, type);
            }
            Type element = ElementType(type);
            if (element != null)
            {
                IList list = (IList)value;
                int index = int.Parse(path[offset], CultureInfo.InvariantCulture);
                list[index] = Replace(list[index], element, path, offset + 1, change);
            }
            else
            {
                FieldInfo field = type.GetField(path[offset], BindingFlags.Public | BindingFlags.Instance);
                if (field == null || field.IsNotSerialized || field.IsInitOnly)
                {
                    throw new ArgumentException("The field is not editable.");
                }
                field.SetValue(value, Replace(field.GetValue(value), field.FieldType, path, offset + 1, change));
            }
            return value;
        }

        private static object Copy(
            object value, Type type, string path, int depth, List<DebugDataField> fields, ref int nodes)
        {
            if (depth > MaxDepth || ++nodes > MaxNodes)
            {
                throw new ArgumentException("Data is too large or cyclic for this editor.");
            }

            if (IsScalar(type))
            {
                return CopyScalar(value, type, path, fields);
            }

            Type element = ElementType(type);

            if (element != null)
            {
                return CopyList(value, type, element, path, depth, fields, ref nodes);
            }

            return CopyObject(value, type, path, depth, fields, ref nodes);
        }

        private static object CopyScalar(object value, Type type, string path, List<DebugDataField> fields)
        {
            string text = Format(value);

            if (text.Length > MaxTextLength)
            {
                throw new ArgumentException("Text exceeds the editor limit.");
            }

            if (path.Length > 0)
            {
                fields?.Add(new DebugDataField(path, text, Kind(type),
                    type.IsEnum ? "Allowed: " + string.Join(", ", Enum.GetNames(type)) : string.Empty,
                    value == null));
            }

            return value;
        }

        private static object CopyList(
            object value,
            Type type,
            Type element,
            string path,
            int depth,
            List<DebugDataField> fields,
            ref int nodes)
        {
            IList source = value as IList;
            int count = source?.Count ?? 0;

            if (count > MaxItems)
            {
                throw new ArgumentException("The list limit is 512 items.");
            }

            if (path.Length > 0)
            {
                fields?.Add(new DebugDataField(path, count + " items", DebugDataValueKind.List, isNull: value == null));
            }

            if (source == null)
            {
                return null;
            }

            IList result = CreateList(type, element, count);

            for (int index = 0; index < count; index++)
            {
                string itemPath = Join(path, index.ToString(CultureInfo.InvariantCulture));
                Put(result, type, index, Copy(source[index], element, itemPath, depth + 1, fields, ref nodes));
            }

            return result;
        }

        private static object CopyObject(
            object value,
            Type type,
            string path,
            int depth,
            List<DebugDataField> fields,
            ref int nodes)
        {
            RequireEditableType(type);

            if (path.Length > 0)
            {
                fields?.Add(new DebugDataField(path, type.Name, DebugDataValueKind.Object, isNull: value == null));
            }

            if (value == null)
            {
                return null;
            }

            if (value.GetType() != type)
            {
                throw new ArgumentException("Polymorphic data requires a dedicated owner adapter.");
            }

            RejectHiddenState(type);
            object copy = Activator.CreateInstance(type, true);
            FieldInfo[] members = type.GetFields(BindingFlags.Instance | BindingFlags.Public);
            Array.Sort(members, (left, right) => string.CompareOrdinal(left.Name, right.Name));

            foreach (FieldInfo member in members)
            {
                if (member.IsNotSerialized)
                {
                    continue;
                }

                if (member.IsInitOnly)
                {
                    throw new ArgumentException("Readonly DTO fields are not supported: " + member.Name);
                }

                member.SetValue(
                    copy,
                    Copy(member.GetValue(value), member.FieldType, Join(path, member.Name), depth + 1, fields, ref nodes));
            }

            return copy;
        }

        private static void RequireEditableType(Type type)
        {
            if (!type.IsSerializable || type.IsAbstract || type.IsInterface ||
                typeof(Delegate).IsAssignableFrom(type) || typeof(IEnumerable).IsAssignableFrom(type) ||
                type.Namespace?.StartsWith("UnityEngine", StringComparison.Ordinal) == true)
            {
                throw new ArgumentException("Unsupported data type: " + type.Name);
            }
        }

        /// <summary>Rejects Unity objects and non-public serialized state that a public-field snapshot would lose.</summary>
        private static void RejectHiddenState(Type type)
        {
            for (Type current = type; current != null && current != typeof(object); current = current.BaseType)
            {
                if (current.FullName == "UnityEngine.Object")
                {
                    throw new ArgumentException("Unity objects cannot be edited as data.");
                }

                foreach (FieldInfo hidden in current.GetFields(
                             BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                {
                    if (!hidden.IsNotSerialized)
                    {
                        throw new ArgumentException("Use a public-field DTO snapshot: " + hidden.Name);
                    }
                }
            }
        }

        private static string Join(string path, string name) => path.Length == 0 ? name : path + "/" + name;

        private static Type ElementType(Type type)
        {
            if (type.IsArray && type.GetArrayRank() == 1)
            {
                return type.GetElementType();
            }
            return type.IsGenericType && type.GetGenericTypeDefinition() == typeof(List<>)
                ? type.GetGenericArguments()[0] : null;
        }

        private static IList CreateList(Type type, Type element, int count) =>
            type.IsArray ? (IList)Array.CreateInstance(element, count) : (IList)Activator.CreateInstance(type);

        private static void Put(IList list, Type type, int index, object value)
        {
            if (type.IsArray)
            {
                list[index] = value;
            }
            else
            {
                list.Add(value);
            }
        }

        private static bool IsScalar(Type type) =>
            type == typeof(string) || type.IsEnum || type == typeof(bool) ||
            type == typeof(byte) || type == typeof(sbyte) || type == typeof(short) ||
            type == typeof(ushort) || type == typeof(int) || type == typeof(uint) ||
            type == typeof(long) || type == typeof(ulong) || type == typeof(float) ||
            type == typeof(double) || type == typeof(decimal);

        private static DebugDataValueKind Kind(Type type) =>
            type == typeof(bool) ? DebugDataValueKind.Boolean :
            type == typeof(string) || type.IsEnum ? DebugDataValueKind.Text :
            type == typeof(float) || type == typeof(double) || type == typeof(decimal)
                ? DebugDataValueKind.Number : DebugDataValueKind.Integer;

        private static string Format(object value) =>
            value is float single ? single.ToString("R", CultureInfo.InvariantCulture) :
            value is double number ? number.ToString("R", CultureInfo.InvariantCulture) :
            Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty;

        private static object Parse(string text, Type type)
        {
            if (!IsScalar(type))
            {
                throw new ArgumentException("Select a scalar field to enter a value.");
            }
            if (type.IsEnum)
            {
                object parsed = Enum.Parse(type, text, false);
                if (!Enum.IsDefined(type, parsed))
                {
                    throw new ArgumentException("Choose a declared enum value.");
                }
                return parsed;
            }
            object result = Convert.ChangeType(text, type, CultureInfo.InvariantCulture);
            if (result is float single && (float.IsNaN(single) || float.IsInfinity(single)) ||
                result is double number && (double.IsNaN(number) || double.IsInfinity(number)))
            {
                throw new ArgumentException("Numbers must be finite.");
            }
            return result;
        }
    }
}
