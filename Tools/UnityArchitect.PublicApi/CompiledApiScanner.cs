using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Text;

namespace UnityArchitect.Tools.PublicApi
{
    internal static class CompiledApiScanner
    {
        public static IReadOnlyList<PublicApiInventory.ApiEntry> Scan(
            PublicApiInventory.AssemblyInput assembly,
            string compiledPath,
            IReadOnlyDictionary<string, string> typeSources)
        {
            using FileStream stream = File.OpenRead(compiledPath);
            using PEReader peReader = new(stream);
            if (!peReader.HasMetadata)
            {
                throw new InvalidDataException(
                    $"Assembly has no metadata: {compiledPath}.");
            }

            MetadataReader reader = peReader.GetMetadataReader();
            MetadataTypeProvider provider = new(reader);
            List<PublicApiInventory.ApiEntry> entries = new();
            foreach (TypeDefinitionHandle typeHandle in reader.TypeDefinitions)
            {
                if (!IsApiType(reader, typeHandle))
                {
                    continue;
                }

                TypeDefinition type = reader.GetTypeDefinition(typeHandle);
                string typeName = GetTypeName(reader, typeHandle);
                string visibility = GetTypeVisibility(type.Attributes);
                string typeKind = GetTypeKind(reader, type, provider);
                string? sourcePath = FindSourcePath(
                    assembly.Name,
                    typeName,
                    typeSources);
                entries.Add(
                    CreateEntry(
                        assembly,
                        typeName,
                        "type",
                        visibility,
                        FormatTypeSignature(reader, typeHandle, provider),
                        sourcePath));

                HashSet<MethodDefinitionHandle> accessors = CollectAccessors(reader, type);
                bool protectedAccessible = (type.Attributes & TypeAttributes.Sealed) == 0;
                bool isEnum = typeKind == "enum";
                bool isDelegate = typeKind == "delegate";

                foreach (FieldDefinitionHandle fieldHandle in type.GetFields())
                {
                    FieldDefinition field = reader.GetFieldDefinition(fieldHandle);
                    if (!IsApiField(field.Attributes, protectedAccessible))
                    {
                        continue;
                    }

                    string fieldName = reader.GetString(field.Name);
                    if (fieldName == "value__" || fieldName.Contains("k__BackingField"))
                    {
                        continue;
                    }

                    string kind = isEnum && (field.Attributes & FieldAttributes.Literal) != 0
                        ? "enum-value"
                        : "field";
                    entries.Add(
                        CreateEntry(
                            assembly,
                            typeName,
                            kind,
                            GetFieldVisibility(field.Attributes),
                            FormatFieldSignature(reader, field, provider),
                            sourcePath));
                }

                foreach (PropertyDefinitionHandle propertyHandle in type.GetProperties())
                {
                    PropertyDefinition property = reader.GetPropertyDefinition(propertyHandle);
                    PropertyAccessors propertyAccessors = property.GetAccessors();
                    string? propertyVisibility = GetAccessorVisibility(
                        reader,
                        new[] { propertyAccessors.Getter, propertyAccessors.Setter },
                        protectedAccessible);
                    if (propertyVisibility == null)
                    {
                        continue;
                    }

                    entries.Add(
                        CreateEntry(
                            assembly,
                            typeName,
                            "property",
                            propertyVisibility,
                            FormatPropertySignature(reader, property, propertyAccessors, provider),
                            sourcePath));
                }

                foreach (EventDefinitionHandle eventHandle in type.GetEvents())
                {
                    EventDefinition eventDefinition = reader.GetEventDefinition(eventHandle);
                    EventAccessors eventAccessors = eventDefinition.GetAccessors();
                    string? eventVisibility = GetAccessorVisibility(
                        reader,
                        new[] { eventAccessors.Adder, eventAccessors.Remover },
                        protectedAccessible);
                    if (eventVisibility == null)
                    {
                        continue;
                    }

                    entries.Add(
                        CreateEntry(
                            assembly,
                            typeName,
                            "event",
                            eventVisibility,
                            FormatEventSignature(reader, eventDefinition, eventAccessors, provider),
                            sourcePath));
                }

                foreach (MethodDefinitionHandle methodHandle in type.GetMethods())
                {
                    if (isDelegate || accessors.Contains(methodHandle))
                    {
                        continue;
                    }

                    MethodDefinition method = reader.GetMethodDefinition(methodHandle);
                    if (!IsApiMethod(method.Attributes, protectedAccessible))
                    {
                        continue;
                    }

                    string methodName = reader.GetString(method.Name);
                    string kind = methodName == ".ctor" ? "constructor" : "method";
                    entries.Add(
                        CreateEntry(
                            assembly,
                            typeName,
                            kind,
                            GetMethodVisibility(method.Attributes),
                            FormatMethodSignature(reader, method, provider),
                            sourcePath));
                }
            }

            return entries;
        }

        private static PublicApiInventory.ApiEntry CreateEntry(
            PublicApiInventory.AssemblyInput assembly,
            string typeName,
            string kind,
            string visibility,
            string signature,
            string? sourcePath)
        {
            return new PublicApiInventory.ApiEntry
            {
                Assembly = assembly.Name,
                OwnerKind = assembly.Ownership.Kind,
                PrimaryOwner = assembly.Ownership.PrimaryOwner,
                Owners = assembly.Ownership.Owners,
                Campaign = assembly.Ownership.Campaign,
                Type = typeName,
                Kind = kind,
                Visibility = visibility,
                Signature = signature,
                SourceMode = "compiled-metadata",
                SourcePath = sourcePath,
            };
        }

        private static string FormatTypeSignature(
            MetadataReader reader,
            TypeDefinitionHandle typeHandle,
            MetadataTypeProvider provider)
        {
            TypeDefinition type = reader.GetTypeDefinition(typeHandle);
            string typeName = GetTypeName(reader, typeHandle);
            string kind = GetTypeKind(reader, type, provider);
            if (kind == "delegate")
            {
                MethodDefinition? invoke = type.GetMethods()
                    .Select(handle => reader.GetMethodDefinition(handle))
                    .FirstOrDefault(method => reader.GetString(method.Name) == "Invoke");
                if (invoke.HasValue)
                {
                    MethodSignature<string> invokeSignature = invoke.Value.DecodeSignature(
                        provider,
                        null);
                    string parameters = FormatParameters(reader, invoke.Value, invokeSignature);
                    return $"{GetTypeVisibility(type.Attributes)} delegate " +
                        $"{invokeSignature.ReturnType} {typeName}({parameters})";
                }
            }

            List<string> bases = new();
            if (!type.BaseType.IsNil)
            {
                string baseType = provider.FormatHandle(type.BaseType);
                if (baseType != "System.Object" &&
                    baseType != "System.ValueType" &&
                    baseType != "System.Enum" &&
                    baseType != "System.MulticastDelegate")
                {
                    bases.Add(baseType);
                }
            }

            bases.AddRange(
                type.GetInterfaceImplementations()
                    .Select(handle => reader.GetInterfaceImplementation(handle))
                    .Select(item => provider.FormatHandle(item.Interface))
                    .Order(StringComparer.Ordinal));
            string inheritance = bases.Count == 0 ? string.Empty : " : " + string.Join(", ", bases);
            string constraints = FormatGenericConstraints(
                reader,
                type.GetGenericParameters(),
                provider);
            return $"{GetTypeVisibility(type.Attributes)}{FormatTypeModifiers(type.Attributes)} " +
                $"{kind} {typeName}{inheritance}{constraints}";
        }

        private static string FormatFieldSignature(
            MetadataReader reader,
            FieldDefinition field,
            MetadataTypeProvider provider)
        {
            string visibility = GetFieldVisibility(field.Attributes);
            string modifiers = string.Empty;
            if ((field.Attributes & FieldAttributes.Static) != 0)
            {
                modifiers += " static";
            }

            if ((field.Attributes & FieldAttributes.Literal) != 0)
            {
                modifiers += " const";
            }
            else if ((field.Attributes & FieldAttributes.InitOnly) != 0)
            {
                modifiers += " readonly";
            }

            string fieldType = field.DecodeSignature(provider, null);
            string fieldName = reader.GetString(field.Name);
            string constant = FormatConstant(reader, field.GetDefaultValue());
            return $"{visibility}{modifiers} {fieldType} {fieldName}{constant}";
        }

        private static string FormatPropertySignature(
            MetadataReader reader,
            PropertyDefinition property,
            PropertyAccessors accessors,
            MetadataTypeProvider provider)
        {
            MethodSignature<string> signature = property.DecodeSignature(provider, null);
            string propertyName = reader.GetString(property.Name);
            string parameters = signature.ParameterTypes.Length == 0
                ? string.Empty
                : "[" + string.Join(", ", signature.ParameterTypes) + "]";
            string getter = FormatAccessor(reader, accessors.Getter, "get");
            string setter = FormatAccessor(reader, accessors.Setter, "set");
            MethodDefinitionHandle representative = !accessors.Getter.IsNil
                ? accessors.Getter
                : accessors.Setter;
            string modifiers = representative.IsNil
                ? string.Empty
                : FormatMethodModifiers(reader.GetMethodDefinition(representative).Attributes);
            return $"{modifiers}{signature.ReturnType} {propertyName}{parameters} " +
                $"{{ {getter}{setter}}}";
        }

        private static string FormatEventSignature(
            MetadataReader reader,
            EventDefinition eventDefinition,
            EventAccessors accessors,
            MetadataTypeProvider provider)
        {
            string eventType = provider.FormatHandle(eventDefinition.Type);
            string eventName = reader.GetString(eventDefinition.Name);
            string add = FormatAccessor(reader, accessors.Adder, "add");
            string remove = FormatAccessor(reader, accessors.Remover, "remove");
            MethodDefinitionHandle representative = !accessors.Adder.IsNil
                ? accessors.Adder
                : accessors.Remover;
            string modifiers = representative.IsNil
                ? string.Empty
                : FormatMethodModifiers(reader.GetMethodDefinition(representative).Attributes);
            return $"{modifiers}event {eventType} {eventName} {{ {add}{remove}}}";
        }

        private static string FormatMethodSignature(
            MetadataReader reader,
            MethodDefinition method,
            MetadataTypeProvider provider)
        {
            MethodSignature<string> signature = method.DecodeSignature(provider, null);
            string name = reader.GetString(method.Name);
            string displayName = name == ".ctor" ? "ctor" : name;
            string genericNames = FormatGenericNames(reader, method.GetGenericParameters());
            string constraints = FormatGenericConstraints(
                reader,
                method.GetGenericParameters(),
                provider);
            string returnPrefix = name == ".ctor" ? string.Empty : signature.ReturnType + " ";
            return $"{GetMethodVisibility(method.Attributes)}" +
                $"{FormatMethodModifiers(method.Attributes)} {returnPrefix}{displayName}" +
                $"{genericNames}({FormatParameters(reader, method, signature)}){constraints}";
        }

        private static string FormatParameters(
            MetadataReader reader,
            MethodDefinition method,
            MethodSignature<string> signature)
        {
            Dictionary<int, Parameter> parameters = method.GetParameters()
                .Select(handle => reader.GetParameter(handle))
                .Where(parameter => parameter.SequenceNumber > 0)
                .ToDictionary(parameter => parameter.SequenceNumber);
            List<string> formattedParameters = new();
            for (int index = 0; index < signature.ParameterTypes.Length; index++)
            {
                parameters.TryGetValue(index + 1, out Parameter parameter);
                string type = signature.ParameterTypes[index];
                string modifier = string.Empty;
                if (type.EndsWith("&", StringComparison.Ordinal))
                {
                    type = type[..^1];
                    modifier = (parameter.Attributes & ParameterAttributes.Out) != 0
                        ? "out "
                        : (parameter.Attributes & ParameterAttributes.In) != 0
                            ? "in "
                            : "ref ";
                }

                string parameterName = parameter.Name.IsNil
                    ? $"arg{index}"
                    : reader.GetString(parameter.Name);
                string defaultValue = FormatConstant(reader, parameter.GetDefaultValue());
                formattedParameters.Add($"{modifier}{type} {parameterName}{defaultValue}");
            }

            return string.Join(", ", formattedParameters);
        }

        private static string FormatTypeModifiers(TypeAttributes attributes)
        {
            if ((attributes & TypeAttributes.Abstract) != 0 &&
                (attributes & TypeAttributes.Sealed) != 0)
            {
                return " static";
            }

            string result = string.Empty;
            if ((attributes & TypeAttributes.Abstract) != 0)
            {
                result += " abstract";
            }

            if ((attributes & TypeAttributes.Sealed) != 0)
            {
                result += " sealed";
            }

            return result;
        }

        private static string FormatMethodModifiers(MethodAttributes attributes)
        {
            List<string> modifiers = new();
            if ((attributes & MethodAttributes.Static) != 0)
            {
                modifiers.Add("static");
            }

            if ((attributes & MethodAttributes.Abstract) != 0)
            {
                modifiers.Add("abstract");
            }
            else if ((attributes & MethodAttributes.Virtual) != 0)
            {
                bool final = (attributes & MethodAttributes.Final) != 0;
                bool newSlot = (attributes & MethodAttributes.NewSlot) != 0;
                if (final)
                {
                    modifiers.Add("sealed override");
                }
                else
                {
                    modifiers.Add(newSlot ? "virtual" : "override");
                }
            }

            return modifiers.Count == 0 ? string.Empty : " " + string.Join(" ", modifiers);
        }

        private static string FormatGenericNames(
            MetadataReader reader,
            GenericParameterHandleCollection handles)
        {
            List<string> names = handles
                .Select(handle => reader.GetString(reader.GetGenericParameter(handle).Name))
                .ToList();
            return names.Count == 0 ? string.Empty : "<" + string.Join(", ", names) + ">";
        }

        private static string FormatGenericConstraints(
            MetadataReader reader,
            GenericParameterHandleCollection handles,
            MetadataTypeProvider provider)
        {
            List<string> clauses = new();
            foreach (GenericParameterHandle handle in handles)
            {
                GenericParameter parameter = reader.GetGenericParameter(handle);
                List<string> constraints = new();
                GenericParameterAttributes attributes = parameter.Attributes;
                if ((attributes & GenericParameterAttributes.ReferenceTypeConstraint) != 0)
                {
                    constraints.Add("class");
                }

                if ((attributes & GenericParameterAttributes.NotNullableValueTypeConstraint) != 0)
                {
                    constraints.Add("struct");
                }

                constraints.AddRange(
                    parameter.GetConstraints()
                        .Select(item => reader.GetGenericParameterConstraint(item))
                        .Select(item => provider.FormatHandle(item.Type)));
                if ((attributes & GenericParameterAttributes.DefaultConstructorConstraint) != 0)
                {
                    constraints.Add("new()");
                }

                if (constraints.Count > 0)
                {
                    clauses.Add(
                        $" where {reader.GetString(parameter.Name)} : " +
                        string.Join(", ", constraints));
                }
            }

            return string.Concat(clauses);
        }

        private static string FormatAccessor(
            MetadataReader reader,
            MethodDefinitionHandle handle,
            string name)
        {
            if (handle.IsNil)
            {
                return string.Empty;
            }

            MethodDefinition method = reader.GetMethodDefinition(handle);
            return $"{GetMethodVisibility(method.Attributes)} {name}; ";
        }

        private static HashSet<MethodDefinitionHandle> CollectAccessors(
            MetadataReader reader,
            TypeDefinition type)
        {
            HashSet<MethodDefinitionHandle> result = new();
            foreach (PropertyDefinitionHandle handle in type.GetProperties())
            {
                PropertyAccessors accessors = reader.GetPropertyDefinition(handle).GetAccessors();
                AddIfPresent(result, accessors.Getter);
                AddIfPresent(result, accessors.Setter);
                foreach (MethodDefinitionHandle other in accessors.Others)
                {
                    AddIfPresent(result, other);
                }
            }

            foreach (EventDefinitionHandle handle in type.GetEvents())
            {
                EventAccessors accessors = reader.GetEventDefinition(handle).GetAccessors();
                AddIfPresent(result, accessors.Adder);
                AddIfPresent(result, accessors.Remover);
                AddIfPresent(result, accessors.Raiser);
                foreach (MethodDefinitionHandle other in accessors.Others)
                {
                    AddIfPresent(result, other);
                }
            }

            return result;
        }

        private static void AddIfPresent(
            ISet<MethodDefinitionHandle> target,
            MethodDefinitionHandle handle)
        {
            if (!handle.IsNil)
            {
                target.Add(handle);
            }
        }

        private static string? GetAccessorVisibility(
            MetadataReader reader,
            IEnumerable<MethodDefinitionHandle> handles,
            bool protectedAccessible)
        {
            List<MethodAttributes> attributes = handles
                .Where(handle => !handle.IsNil)
                .Select(handle => reader.GetMethodDefinition(handle).Attributes)
                .Where(item => IsApiMethod(item, protectedAccessible))
                .ToList();
            if (attributes.Count == 0)
            {
                return null;
            }

            return attributes.Any(item => (item & MethodAttributes.MemberAccessMask) ==
                MethodAttributes.Public)
                ? "public"
                : "protected";
        }

        private static bool IsApiType(MetadataReader reader, TypeDefinitionHandle handle)
        {
            TypeDefinition type = reader.GetTypeDefinition(handle);
            TypeAttributes visibility = type.Attributes & TypeAttributes.VisibilityMask;
            bool localVisible = visibility == TypeAttributes.Public ||
                visibility == TypeAttributes.NestedPublic ||
                visibility == TypeAttributes.NestedFamily ||
                visibility == TypeAttributes.NestedFamORAssem;
            if (!localVisible)
            {
                return false;
            }

            TypeDefinitionHandle parentHandle = type.GetDeclaringType();
            if (parentHandle.IsNil)
            {
                return true;
            }

            TypeDefinition parent = reader.GetTypeDefinition(parentHandle);
            if ((visibility == TypeAttributes.NestedFamily ||
                 visibility == TypeAttributes.NestedFamORAssem) &&
                (parent.Attributes & TypeAttributes.Sealed) != 0)
            {
                return false;
            }

            return IsApiType(reader, parentHandle);
        }

        private static bool IsApiField(FieldAttributes attributes, bool protectedAccessible)
        {
            FieldAttributes access = attributes & FieldAttributes.FieldAccessMask;
            return access == FieldAttributes.Public ||
                protectedAccessible &&
                (access == FieldAttributes.Family || access == FieldAttributes.FamORAssem);
        }

        private static bool IsApiMethod(MethodAttributes attributes, bool protectedAccessible)
        {
            MethodAttributes access = attributes & MethodAttributes.MemberAccessMask;
            return access == MethodAttributes.Public ||
                protectedAccessible &&
                (access == MethodAttributes.Family || access == MethodAttributes.FamORAssem);
        }

        private static string GetTypeVisibility(TypeAttributes attributes)
        {
            TypeAttributes visibility = attributes & TypeAttributes.VisibilityMask;
            return visibility == TypeAttributes.Public || visibility == TypeAttributes.NestedPublic
                ? "public"
                : "protected";
        }

        private static string GetFieldVisibility(FieldAttributes attributes)
        {
            return (attributes & FieldAttributes.FieldAccessMask) == FieldAttributes.Public
                ? "public"
                : "protected";
        }

        private static string GetMethodVisibility(MethodAttributes attributes)
        {
            return (attributes & MethodAttributes.MemberAccessMask) == MethodAttributes.Public
                ? "public"
                : "protected";
        }

        private static string GetTypeKind(
            MetadataReader reader,
            TypeDefinition type,
            MetadataTypeProvider provider)
        {
            if ((type.Attributes & TypeAttributes.Interface) != 0)
            {
                return "interface";
            }

            string baseType = type.BaseType.IsNil
                ? string.Empty
                : provider.FormatHandle(type.BaseType);
            return baseType switch
            {
                "System.Enum" => "enum",
                "System.ValueType" => "struct",
                "System.MulticastDelegate" => "delegate",
                _ => "class",
            };
        }

        private static string GetTypeName(MetadataReader reader, TypeDefinitionHandle handle)
        {
            TypeDefinition type = reader.GetTypeDefinition(handle);
            string name = reader.GetString(type.Name);
            TypeDefinitionHandle parent = type.GetDeclaringType();
            if (!parent.IsNil)
            {
                return GetTypeName(reader, parent) + "+" + name;
            }

            string typeNamespace = reader.GetString(type.Namespace);
            return string.IsNullOrEmpty(typeNamespace) ? name : typeNamespace + "." + name;
        }

        private static string? FindSourcePath(
            string assembly,
            string typeName,
            IReadOnlyDictionary<string, string> typeSources)
        {
            if (typeSources.TryGetValue($"{assembly}|{typeName}", out string? sourcePath))
            {
                return sourcePath;
            }

            typeSources.TryGetValue(
                $"{assembly}|{typeName.Replace('+', '.')}",
                out sourcePath);
            return sourcePath;
        }

        private static string FormatConstant(MetadataReader reader, ConstantHandle handle)
        {
            if (handle.IsNil)
            {
                return string.Empty;
            }

            Constant constant = reader.GetConstant(handle);
            BlobReader value = reader.GetBlobReader(constant.Value);
            object? decoded = constant.TypeCode switch
            {
                ConstantTypeCode.Boolean => value.ReadBoolean(),
                ConstantTypeCode.Char => (char)value.ReadUInt16(),
                ConstantTypeCode.SByte => value.ReadSByte(),
                ConstantTypeCode.Byte => value.ReadByte(),
                ConstantTypeCode.Int16 => value.ReadInt16(),
                ConstantTypeCode.UInt16 => value.ReadUInt16(),
                ConstantTypeCode.Int32 => value.ReadInt32(),
                ConstantTypeCode.UInt32 => value.ReadUInt32(),
                ConstantTypeCode.Int64 => value.ReadInt64(),
                ConstantTypeCode.UInt64 => value.ReadUInt64(),
                ConstantTypeCode.Single => value.ReadSingle(),
                ConstantTypeCode.Double => value.ReadDouble(),
                ConstantTypeCode.String => Encoding.Unicode.GetString(value.ReadBytes(value.Length)),
                ConstantTypeCode.NullReference => null,
                _ => "<unsupported>",
            };
            return decoded switch
            {
                null => " = null",
                string text => $" = \"{text.Replace("\"", "\\\"")}\"",
                char character => $" = '{character}'",
                bool boolean => boolean ? " = true" : " = false",
                IFormattable formattable =>
                    " = " + formattable.ToString(null, CultureInfo.InvariantCulture),
                _ => " = " + decoded,
            };
        }

        private sealed class MetadataTypeProvider : ISignatureTypeProvider<string, object?>
        {
            private readonly MetadataReader _reader;

            public MetadataTypeProvider(MetadataReader reader)
            {
                _reader = reader;
            }

            public string FormatHandle(EntityHandle handle)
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
                    _ => "<unknown-type>",
                };
            }

            public string GetArrayType(string elementType, ArrayShape shape)
            {
                string commas = shape.Rank <= 1 ? string.Empty : new string(',', shape.Rank - 1);
                return elementType + "[" + commas + "]";
            }

            public string GetByReferenceType(string elementType)
            {
                return elementType + "&";
            }

            public string GetFunctionPointerType(MethodSignature<string> signature)
            {
                return "delegate*(" + string.Join(", ", signature.ParameterTypes) +
                    ")->" + signature.ReturnType;
            }

            public string GetGenericInstantiation(
                string genericType,
                ImmutableArray<string> typeArguments)
            {
                int arity = genericType.LastIndexOf('`');
                string name = arity >= 0 ? genericType[..arity] : genericType;
                return name + "<" + string.Join(", ", typeArguments) + ">";
            }

            public string GetGenericMethodParameter(object? genericContext, int index)
            {
                return "!!" + index.ToString(CultureInfo.InvariantCulture);
            }

            public string GetGenericTypeParameter(object? genericContext, int index)
            {
                return "!" + index.ToString(CultureInfo.InvariantCulture);
            }

            public string GetModifiedType(string modifier, string unmodifiedType, bool isRequired)
            {
                return unmodifiedType;
            }

            public string GetPinnedType(string elementType)
            {
                return elementType;
            }

            public string GetPointerType(string elementType)
            {
                return elementType + "*";
            }

            public string GetPrimitiveType(PrimitiveTypeCode typeCode)
            {
                return typeCode switch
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
            }

            public string GetSZArrayType(string elementType)
            {
                return elementType + "[]";
            }

            public string GetTypeFromDefinition(
                MetadataReader reader,
                TypeDefinitionHandle handle,
                byte rawTypeKind)
            {
                return GetTypeName(reader, handle);
            }

            public string GetTypeFromReference(
                MetadataReader reader,
                TypeReferenceHandle handle,
                byte rawTypeKind)
            {
                TypeReference type = reader.GetTypeReference(handle);
                string name = reader.GetString(type.Name);
                EntityHandle scope = type.ResolutionScope;
                if (scope.Kind == HandleKind.TypeReference)
                {
                    return GetTypeFromReference(
                        reader,
                        (TypeReferenceHandle)scope,
                        rawTypeKind) + "+" + name;
                }

                string typeNamespace = reader.GetString(type.Namespace);
                return string.IsNullOrEmpty(typeNamespace) ? name : typeNamespace + "." + name;
            }

            public string GetTypeFromSpecification(
                MetadataReader reader,
                object? genericContext,
                TypeSpecificationHandle handle,
                byte rawTypeKind)
            {
                return reader.GetTypeSpecification(handle).DecodeSignature(this, genericContext);
            }
        }
    }
}
