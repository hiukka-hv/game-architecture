using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;

namespace UnityArchitect.Tools.PublicApi
{
    internal static class CompiledApiReferenceScanner
    {
        public static ReferenceIndex CreateIndex(
            IReadOnlyCollection<PublicApiInventory.ApiEntry> apiEntries)
        {
            ReferenceIndex index = new();
            foreach (PublicApiInventory.ApiEntry entry in apiEntries)
            {
                if (entry.SourceMode != "compiled-metadata")
                {
                    continue;
                }

                string typeKey = TypeKey(entry.Assembly, entry.Type);
                if (entry.Kind == "type")
                {
                    index.Add(typeKey, entry.Id);
                    continue;
                }

                switch (entry.Kind)
                {
                    case "constructor":
                    case "method":
                        MethodIdentity method = ParseMethod(entry.Signature, entry.Kind);
                        index.Add(
                            MethodKey(
                                entry.Assembly,
                                entry.Type,
                                method.Name,
                                method.GenericArity,
                                method.ParameterTypes),
                            entry.Id);
                        break;
                    case "field":
                    case "enum-value":
                        index.Add(
                            FieldKey(entry.Assembly, entry.Type, ParseFieldName(entry.Signature)),
                            entry.Id);
                        break;
                    case "property":
                        AddPropertyAccessors(index, entry);
                        break;
                    case "event":
                        AddEventAccessors(index, entry);
                        break;
                }
            }

            index.ThrowIfAmbiguous();
            return index;
        }

        public static IReadOnlyCollection<string> Scan(
            string assemblyPath,
            ReferenceIndex index)
        {
            using FileStream stream = File.OpenRead(assemblyPath);
            using PEReader peReader = new(stream);
            if (!peReader.HasMetadata)
            {
                throw new InvalidDataException($"Assembly has no metadata: {assemblyPath}.");
            }

            MetadataReader reader = peReader.GetMetadataReader();
            string currentAssembly = reader.GetString(reader.GetAssemblyDefinition().Name);
            MetadataTypeProvider provider = new(reader, currentAssembly);
            HashSet<string> result = new(StringComparer.Ordinal);

            foreach (TypeReferenceHandle handle in reader.TypeReferences)
            {
                TypeIdentity type = provider.GetTypeFromReference(reader, handle, 0);
                index.TryAdd(TypeKey(type.Assembly, type.DefinitionName), result);
            }

            foreach (MemberReferenceHandle handle in reader.MemberReferences)
            {
                MemberReference member = reader.GetMemberReference(handle);
                TypeIdentity declaringType = provider.FormatHandle(member.Parent);
                if (string.IsNullOrEmpty(declaringType.Assembly))
                {
                    continue;
                }

                string name = reader.GetString(member.Name);
                if (member.GetKind() == MemberReferenceKind.Field)
                {
                    index.TryAdd(
                        FieldKey(declaringType.Assembly, declaringType.DefinitionName, name),
                        result);
                    continue;
                }

                MethodSignature<TypeIdentity> signature = member.DecodeMethodSignature(
                    provider,
                    null);
                index.TryAdd(
                    MethodKey(
                        declaringType.Assembly,
                        declaringType.DefinitionName,
                        name,
                        signature.GenericParameterCount,
                        signature.ParameterTypes.Select(item => item.Name)),
                    result);
            }

            return result.Order(StringComparer.Ordinal).ToList();
        }

        private static void AddPropertyAccessors(
            ReferenceIndex index,
            PublicApiInventory.ApiEntry entry)
        {
            PropertyIdentity property = ParseProperty(entry.Signature);
            if (entry.Signature.Contains(" get;", StringComparison.Ordinal))
            {
                index.Add(
                    MethodKey(
                        entry.Assembly,
                        entry.Type,
                        "get_" + property.Name,
                        0,
                        property.IndexParameterTypes),
                    entry.Id);
            }

            if (entry.Signature.Contains(" set;", StringComparison.Ordinal))
            {
                index.Add(
                    MethodKey(
                        entry.Assembly,
                        entry.Type,
                        "set_" + property.Name,
                        0,
                        property.IndexParameterTypes.Append(property.Type)),
                    entry.Id);
            }
        }

        private static void AddEventAccessors(
            ReferenceIndex index,
            PublicApiInventory.ApiEntry entry)
        {
            EventIdentity eventIdentity = ParseEvent(entry.Signature);
            if (entry.Signature.Contains(" add;", StringComparison.Ordinal))
            {
                index.Add(
                    MethodKey(
                        entry.Assembly,
                        entry.Type,
                        "add_" + eventIdentity.Name,
                        0,
                        new[] { eventIdentity.Type }),
                    entry.Id);
            }

            if (entry.Signature.Contains(" remove;", StringComparison.Ordinal))
            {
                index.Add(
                    MethodKey(
                        entry.Assembly,
                        entry.Type,
                        "remove_" + eventIdentity.Name,
                        0,
                        new[] { eventIdentity.Type }),
                    entry.Id);
            }
        }

        private static MethodIdentity ParseMethod(string signature, string kind)
        {
            int open = signature.IndexOf('(');
            if (open < 0)
            {
                throw new InvalidDataException($"Cannot parse method signature: {signature}.");
            }

            int close = FindMatching(signature, open, '(', ')');
            string prefix = signature[..open].TrimEnd();
            int separator = LastTopLevelWhitespace(prefix);
            string displayName = separator < 0 ? prefix : prefix[(separator + 1)..];
            int genericOpen = displayName.IndexOf('<');
            int genericArity = 0;
            if (genericOpen >= 0)
            {
                int genericClose = FindMatching(displayName, genericOpen, '<', '>');
                genericArity = SplitTopLevel(
                    displayName[(genericOpen + 1)..genericClose],
                    ',').Count;
                displayName = displayName[..genericOpen];
            }

            string name = kind == "constructor" ? ".ctor" : displayName;
            List<string> parameterTypes = SplitTopLevel(signature[(open + 1)..close], ',')
                .Where(item => item.Length > 0)
                .Select(ParseParameterType)
                .ToList();
            return new MethodIdentity(name, genericArity, parameterTypes);
        }

        private static PropertyIdentity ParseProperty(string signature)
        {
            int body = signature.IndexOf('{');
            if (body < 0)
            {
                throw new InvalidDataException($"Cannot parse property signature: {signature}.");
            }

            string declaration = signature[..body].Trim();
            int bracket = declaration.IndexOf('[');
            string head = bracket < 0 ? declaration : declaration[..bracket];
            int separator = LastTopLevelWhitespace(head);
            if (separator < 0)
            {
                throw new InvalidDataException($"Cannot parse property declaration: {signature}.");
            }

            string type = head[..separator].Trim();
            if (type.StartsWith("static", StringComparison.Ordinal))
            {
                type = type["static".Length..];
            }

            string name = head[(separator + 1)..];
            List<string> parameters = new();
            if (bracket >= 0)
            {
                int close = FindMatching(declaration, bracket, '[', ']');
                parameters = SplitTopLevel(declaration[(bracket + 1)..close], ',');
            }

            return new PropertyIdentity(name, type, parameters);
        }

        private static EventIdentity ParseEvent(string signature)
        {
            int marker = signature.IndexOf("event ", StringComparison.Ordinal);
            int body = signature.IndexOf('{');
            if (marker < 0 || body < 0)
            {
                throw new InvalidDataException($"Cannot parse event signature: {signature}.");
            }

            string declaration = signature[(marker + "event ".Length)..body].Trim();
            int separator = LastTopLevelWhitespace(declaration);
            if (separator < 0)
            {
                throw new InvalidDataException($"Cannot parse event declaration: {signature}.");
            }

            return new EventIdentity(
                declaration[(separator + 1)..],
                declaration[..separator].Trim());
        }

        private static string ParseFieldName(string signature)
        {
            int equals = signature.IndexOf(" = ", StringComparison.Ordinal);
            string declaration = equals < 0 ? signature : signature[..equals];
            int separator = LastTopLevelWhitespace(declaration);
            if (separator < 0)
            {
                throw new InvalidDataException($"Cannot parse field signature: {signature}.");
            }

            return declaration[(separator + 1)..].Trim();
        }

        private static string ParseParameterType(string parameter)
        {
            string value = RemoveTopLevelDefault(parameter.Trim());
            foreach (string modifier in new[] { "ref ", "out ", "in " })
            {
                if (value.StartsWith(modifier, StringComparison.Ordinal))
                {
                    value = value[modifier.Length..];
                    break;
                }
            }

            int separator = LastTopLevelWhitespace(value);
            if (separator < 0)
            {
                throw new InvalidDataException($"Cannot parse parameter: {parameter}.");
            }

            string type = value[..separator].Trim();
            if (parameter.StartsWith("ref ", StringComparison.Ordinal) ||
                parameter.StartsWith("out ", StringComparison.Ordinal) ||
                parameter.StartsWith("in ", StringComparison.Ordinal))
            {
                type += "&";
            }

            return type;
        }

        private static string RemoveTopLevelDefault(string value)
        {
            int angle = 0;
            int square = 0;
            int round = 0;
            bool quoted = false;
            for (int index = 0; index < value.Length - 2; index++)
            {
                char current = value[index];
                if (current == '"' && (index == 0 || value[index - 1] != '\\'))
                {
                    quoted = !quoted;
                }

                if (quoted)
                {
                    continue;
                }

                UpdateDepth(current, ref angle, ref square, ref round);
                if (angle == 0 && square == 0 && round == 0 &&
                    value.AsSpan(index).StartsWith(" = ", StringComparison.Ordinal))
                {
                    return value[..index];
                }
            }

            return value;
        }

        private static List<string> SplitTopLevel(string value, char separator)
        {
            List<string> result = new();
            int start = 0;
            int angle = 0;
            int square = 0;
            int round = 0;
            for (int index = 0; index < value.Length; index++)
            {
                UpdateDepth(value[index], ref angle, ref square, ref round);
                if (value[index] == separator && angle == 0 && square == 0 && round == 0)
                {
                    result.Add(value[start..index].Trim());
                    start = index + 1;
                }
            }

            string final = value[start..].Trim();
            if (final.Length > 0)
            {
                result.Add(final);
            }

            return result;
        }

        private static int LastTopLevelWhitespace(string value)
        {
            int angle = 0;
            int square = 0;
            int round = 0;
            int result = -1;
            for (int index = 0; index < value.Length; index++)
            {
                UpdateDepth(value[index], ref angle, ref square, ref round);
                if (char.IsWhiteSpace(value[index]) && angle == 0 && square == 0 && round == 0)
                {
                    result = index;
                }
            }

            return result;
        }

        private static int FindMatching(string value, int start, char open, char close)
        {
            int depth = 0;
            for (int index = start; index < value.Length; index++)
            {
                if (value[index] == open)
                {
                    depth++;
                }
                else if (value[index] == close && --depth == 0)
                {
                    return index;
                }
            }

            throw new InvalidDataException($"Unbalanced signature: {value}.");
        }

        private static void UpdateDepth(
            char value,
            ref int angle,
            ref int square,
            ref int round)
        {
            switch (value)
            {
                case '<':
                    angle++;
                    break;
                case '>':
                    angle--;
                    break;
                case '[':
                    square++;
                    break;
                case ']':
                    square--;
                    break;
                case '(':
                    round++;
                    break;
                case ')':
                    round--;
                    break;
            }
        }

        private static string TypeKey(string assembly, string type)
        {
            return $"T|{assembly}|{NormalizeDefinitionName(type)}";
        }

        private static string FieldKey(string assembly, string type, string name)
        {
            return $"F|{assembly}|{NormalizeDefinitionName(type)}|{name}";
        }

        private static string MethodKey(
            string assembly,
            string type,
            string name,
            int genericArity,
            IEnumerable<string> parameterTypes)
        {
            return $"M|{assembly}|{NormalizeDefinitionName(type)}|{name}|" +
                genericArity.ToString(CultureInfo.InvariantCulture) + "|" +
                string.Join(";", parameterTypes);
        }

        private static string NormalizeDefinitionName(string value)
        {
            int generic = value.IndexOf('<');
            return generic < 0 ? value : value[..generic];
        }

        internal sealed class ReferenceIndex
        {
            private readonly Dictionary<string, string> _apiIds = new(StringComparer.Ordinal);
            private readonly HashSet<string> _ambiguousKeys = new(StringComparer.Ordinal);

            public void Add(string key, string apiId)
            {
                if (_apiIds.TryGetValue(key, out string? existing) && existing != apiId)
                {
                    _ambiguousKeys.Add(key);
                    return;
                }

                _apiIds[key] = apiId;
            }

            public void TryAdd(string key, ISet<string> target)
            {
                if (_apiIds.TryGetValue(key, out string? apiId))
                {
                    target.Add(apiId);
                }
            }

            public void ThrowIfAmbiguous()
            {
                if (_ambiguousKeys.Count > 0)
                {
                    throw new InvalidDataException(
                        "Ambiguous public API reference keys: " +
                        string.Join(", ", _ambiguousKeys.Order(StringComparer.Ordinal)) + ".");
                }
            }
        }

        private sealed record MethodIdentity(
            string Name,
            int GenericArity,
            List<string> ParameterTypes);

        private sealed record PropertyIdentity(
            string Name,
            string Type,
            List<string> IndexParameterTypes);

        private sealed record EventIdentity(string Name, string Type);

        private readonly record struct TypeIdentity(
            string Assembly,
            string Name,
            string DefinitionName);

        private sealed class MetadataTypeProvider : ISignatureTypeProvider<TypeIdentity, object?>
        {
            private readonly MetadataReader _reader;
            private readonly string _currentAssembly;

            public MetadataTypeProvider(MetadataReader reader, string currentAssembly)
            {
                _reader = reader;
                _currentAssembly = currentAssembly;
            }

            public TypeIdentity FormatHandle(EntityHandle handle)
            {
                return handle.Kind switch
                {
                    HandleKind.TypeDefinition => GetTypeFromDefinition(
                        _reader,
                        (TypeDefinitionHandle)handle,
                        0),
                    HandleKind.TypeReference => GetTypeFromReference(
                        _reader,
                        (TypeReferenceHandle)handle,
                        0),
                    HandleKind.TypeSpecification => GetTypeFromSpecification(
                        _reader,
                        null,
                        (TypeSpecificationHandle)handle,
                        0),
                    _ => new TypeIdentity(string.Empty, "<unknown-type>", "<unknown-type>"),
                };
            }

            public TypeIdentity GetArrayType(TypeIdentity elementType, ArrayShape shape)
            {
                string commas = shape.Rank <= 1 ? string.Empty : new string(',', shape.Rank - 1);
                return Decorate(elementType, "[" + commas + "]");
            }

            public TypeIdentity GetByReferenceType(TypeIdentity elementType)
            {
                return Decorate(elementType, "&");
            }

            public TypeIdentity GetFunctionPointerType(MethodSignature<TypeIdentity> signature)
            {
                string name = "delegate*(" + string.Join(", ", signature.ParameterTypes
                    .Select(item => item.Name)) + ")->" + signature.ReturnType.Name;
                return new TypeIdentity(string.Empty, name, name);
            }

            public TypeIdentity GetGenericInstantiation(
                TypeIdentity genericType,
                ImmutableArray<TypeIdentity> typeArguments)
            {
                int arity = genericType.Name.LastIndexOf('`');
                string name = arity >= 0 ? genericType.Name[..arity] : genericType.Name;
                string formatted = name + "<" +
                    string.Join(", ", typeArguments.Select(item => item.Name)) + ">";
                return new TypeIdentity(
                    genericType.Assembly,
                    formatted,
                    genericType.DefinitionName);
            }

            public TypeIdentity GetGenericMethodParameter(object? genericContext, int index)
            {
                string name = "!!" + index.ToString(CultureInfo.InvariantCulture);
                return new TypeIdentity(string.Empty, name, name);
            }

            public TypeIdentity GetGenericTypeParameter(object? genericContext, int index)
            {
                string name = "!" + index.ToString(CultureInfo.InvariantCulture);
                return new TypeIdentity(string.Empty, name, name);
            }

            public TypeIdentity GetModifiedType(
                TypeIdentity modifier,
                TypeIdentity unmodifiedType,
                bool isRequired)
            {
                return unmodifiedType;
            }

            public TypeIdentity GetPinnedType(TypeIdentity elementType)
            {
                return elementType;
            }

            public TypeIdentity GetPointerType(TypeIdentity elementType)
            {
                return Decorate(elementType, "*");
            }

            public TypeIdentity GetPrimitiveType(PrimitiveTypeCode typeCode)
            {
                string name = typeCode switch
                {
                    PrimitiveTypeCode.Boolean => "System.Boolean",
                    PrimitiveTypeCode.Byte => "System.Byte",
                    PrimitiveTypeCode.Char => "System.Char",
                    PrimitiveTypeCode.Double => "System.Double",
                    PrimitiveTypeCode.Int16 => "System.Int16",
                    PrimitiveTypeCode.Int32 => "System.Int32",
                    PrimitiveTypeCode.Int64 => "System.Int64",
                    PrimitiveTypeCode.IntPtr => "System.IntPtr",
                    PrimitiveTypeCode.Object => "System.Object",
                    PrimitiveTypeCode.SByte => "System.SByte",
                    PrimitiveTypeCode.Single => "System.Single",
                    PrimitiveTypeCode.String => "System.String",
                    PrimitiveTypeCode.TypedReference => "System.TypedReference",
                    PrimitiveTypeCode.UInt16 => "System.UInt16",
                    PrimitiveTypeCode.UInt32 => "System.UInt32",
                    PrimitiveTypeCode.UInt64 => "System.UInt64",
                    PrimitiveTypeCode.UIntPtr => "System.UIntPtr",
                    PrimitiveTypeCode.Void => "System.Void",
                    _ => typeCode.ToString(),
                };
                return new TypeIdentity(string.Empty, name, name);
            }

            public TypeIdentity GetSZArrayType(TypeIdentity elementType)
            {
                return Decorate(elementType, "[]");
            }

            public TypeIdentity GetTypeFromDefinition(
                MetadataReader reader,
                TypeDefinitionHandle handle,
                byte rawTypeKind)
            {
                string name = GetDefinitionName(reader, handle);
                return new TypeIdentity(_currentAssembly, name, name);
            }

            public TypeIdentity GetTypeFromReference(
                MetadataReader reader,
                TypeReferenceHandle handle,
                byte rawTypeKind)
            {
                TypeReference type = reader.GetTypeReference(handle);
                string localName = reader.GetString(type.Name);
                EntityHandle scope = type.ResolutionScope;
                if (scope.Kind == HandleKind.TypeReference)
                {
                    TypeIdentity parent = GetTypeFromReference(
                        reader,
                        (TypeReferenceHandle)scope,
                        rawTypeKind);
                    string nested = parent.Name + "+" + localName;
                    return new TypeIdentity(parent.Assembly, nested, nested);
                }

                string typeNamespace = reader.GetString(type.Namespace);
                string name = string.IsNullOrEmpty(typeNamespace)
                    ? localName
                    : typeNamespace + "." + localName;
                string assembly = scope.Kind == HandleKind.AssemblyReference
                    ? reader.GetString(reader.GetAssemblyReference(
                        (AssemblyReferenceHandle)scope).Name)
                    : _currentAssembly;
                return new TypeIdentity(assembly, name, name);
            }

            public TypeIdentity GetTypeFromSpecification(
                MetadataReader reader,
                object? genericContext,
                TypeSpecificationHandle handle,
                byte rawTypeKind)
            {
                return reader.GetTypeSpecification(handle).DecodeSignature(this, genericContext);
            }

            private static TypeIdentity Decorate(TypeIdentity value, string suffix)
            {
                return new TypeIdentity(
                    value.Assembly,
                    value.Name + suffix,
                    value.DefinitionName + suffix);
            }

            private static string GetDefinitionName(
                MetadataReader reader,
                TypeDefinitionHandle handle)
            {
                TypeDefinition type = reader.GetTypeDefinition(handle);
                string name = reader.GetString(type.Name);
                TypeDefinitionHandle parent = type.GetDeclaringType();
                if (!parent.IsNil)
                {
                    return GetDefinitionName(reader, parent) + "+" + name;
                }

                string typeNamespace = reader.GetString(type.Namespace);
                return string.IsNullOrEmpty(typeNamespace) ? name : typeNamespace + "." + name;
            }
        }
    }
}
