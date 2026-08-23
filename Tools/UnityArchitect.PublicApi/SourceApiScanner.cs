using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace UnityArchitect.Tools.PublicApi
{
    internal static class SourceApiScanner
    {
        public static IReadOnlyList<PublicApiInventory.ApiEntry> Scan(
            PublicApiInventory.AssemblyInput assembly,
            string projectRoot)
        {
            List<PublicApiInventory.ApiEntry> entries = new();
            CSharpParseOptions options = new(
                LanguageVersion.Preview,
                DocumentationMode.None,
                SourceCodeKind.Regular,
                assembly.DefineConstraints);
            foreach (string sourcePath in assembly.SourcePaths)
            {
                SyntaxTree tree = CSharpSyntaxTree.ParseText(
                    File.ReadAllText(sourcePath),
                    options,
                    sourcePath);
                SourceWalker walker = new(
                    assembly,
                    NormalizePath(Path.GetRelativePath(projectRoot, sourcePath)),
                    entries);
                walker.Visit(tree.GetRoot());
            }

            return entries;
        }

        private static string NormalizePath(string path)
        {
            return path.Replace('\\', '/');
        }

        private sealed class SourceWalker : CSharpSyntaxWalker
        {
            private readonly PublicApiInventory.AssemblyInput _assembly;
            private readonly string _sourcePath;
            private readonly List<PublicApiInventory.ApiEntry> _entries;
            private readonly Stack<TypeContext> _types = new();

            public SourceWalker(
                PublicApiInventory.AssemblyInput assembly,
                string sourcePath,
                List<PublicApiInventory.ApiEntry> entries)
            {
                _assembly = assembly;
                _sourcePath = sourcePath;
                _entries = entries;
            }

            public override void VisitClassDeclaration(ClassDeclarationSyntax node)
            {
                VisitTypeDeclaration(node, "class", () => base.VisitClassDeclaration(node));
            }

            public override void VisitStructDeclaration(StructDeclarationSyntax node)
            {
                VisitTypeDeclaration(node, "struct", () => base.VisitStructDeclaration(node));
            }

            public override void VisitInterfaceDeclaration(InterfaceDeclarationSyntax node)
            {
                VisitTypeDeclaration(node, "interface", () => base.VisitInterfaceDeclaration(node));
            }

            public override void VisitRecordDeclaration(RecordDeclarationSyntax node)
            {
                string kind = node.ClassOrStructKeyword.IsKind(SyntaxKind.StructKeyword)
                    ? "record struct"
                    : "record";
                VisitTypeDeclaration(node, kind, () => base.VisitRecordDeclaration(node));
            }

            public override void VisitEnumDeclaration(EnumDeclarationSyntax node)
            {
                string visibility = GetTypeVisibility(node.Modifiers);
                bool visible = IsTypeVisible(visibility);
                string typeName = BuildTypeName(node.Identifier.ValueText, 0, node);
                TypeContext context = new(
                    typeName,
                    visible,
                    true,
                    visibility);
                _types.Push(context);
                if (visible)
                {
                    Add(
                        typeName,
                        "type",
                        visibility,
                        $"{visibility} enum {typeName}" + FormatBaseList(node.BaseList));
                    foreach (EnumMemberDeclarationSyntax member in node.Members)
                    {
                        string value = member.EqualsValue == null
                            ? string.Empty
                            : " = " + Normalize(member.EqualsValue.Value);
                        Add(
                            typeName,
                            "enum-value",
                            "public",
                            $"public {member.Identifier.ValueText}{value}");
                    }
                }

                base.VisitEnumDeclaration(node);
                _types.Pop();
            }

            public override void VisitDelegateDeclaration(DelegateDeclarationSyntax node)
            {
                string visibility = GetTypeVisibility(node.Modifiers);
                if (!IsTypeVisible(visibility))
                {
                    return;
                }

                int arity = node.TypeParameterList?.Parameters.Count ?? 0;
                string typeName = BuildTypeName(node.Identifier.ValueText, arity, node);
                string genericNames = node.TypeParameterList?.ToString() ?? string.Empty;
                string constraints = string.Concat(
                    node.ConstraintClauses.Select(clause => " " + Normalize(clause)));
                Add(
                    typeName,
                    "type",
                    visibility,
                    $"{visibility} delegate {Normalize(node.ReturnType)} {typeName}" +
                    $"{genericNames}{Normalize(node.ParameterList)}{constraints}");
            }

            public override void VisitFieldDeclaration(FieldDeclarationSyntax node)
            {
                if (!TryGetMemberContext(node.Modifiers, out TypeContext? context, out string visibility))
                {
                    return;
                }

                string modifiers = FormatFieldModifiers(node.Modifiers);
                string fieldType = Normalize(node.Declaration.Type);
                foreach (VariableDeclaratorSyntax variable in node.Declaration.Variables)
                {
                    string value = node.Modifiers.Any(SyntaxKind.ConstKeyword) &&
                        variable.Initializer != null
                            ? " = " + Normalize(variable.Initializer.Value)
                            : string.Empty;
                    Add(
                        context!.Name,
                        "field",
                        visibility,
                        $"{visibility}{modifiers} {fieldType} " +
                        $"{variable.Identifier.ValueText}{value}");
                }
            }

            public override void VisitEventFieldDeclaration(EventFieldDeclarationSyntax node)
            {
                if (!TryGetMemberContext(node.Modifiers, out TypeContext? context, out string visibility))
                {
                    return;
                }

                string eventType = Normalize(node.Declaration.Type);
                foreach (VariableDeclaratorSyntax variable in node.Declaration.Variables)
                {
                    Add(
                        context!.Name,
                        "event",
                        visibility,
                        $"{visibility}{FormatMemberModifiers(node.Modifiers)} event " +
                        $"{eventType} {variable.Identifier.ValueText}");
                }
            }

            public override void VisitEventDeclaration(EventDeclarationSyntax node)
            {
                if (!TryGetMemberContext(node.Modifiers, out TypeContext? context, out string visibility))
                {
                    return;
                }

                Add(
                    context!.Name,
                    "event",
                    visibility,
                    $"{visibility}{FormatMemberModifiers(node.Modifiers)} event " +
                    $"{Normalize(node.Type)} {node.Identifier.ValueText} " +
                    FormatAccessors(node.AccessorList));
            }

            public override void VisitPropertyDeclaration(PropertyDeclarationSyntax node)
            {
                if (!TryGetMemberContext(node.Modifiers, out TypeContext? context, out string visibility))
                {
                    return;
                }

                Add(
                    context!.Name,
                    "property",
                    visibility,
                    $"{visibility}{FormatMemberModifiers(node.Modifiers)} " +
                    $"{Normalize(node.Type)} {node.Identifier.ValueText} " +
                    FormatAccessors(node.AccessorList));
            }

            public override void VisitIndexerDeclaration(IndexerDeclarationSyntax node)
            {
                if (!TryGetMemberContext(node.Modifiers, out TypeContext? context, out string visibility))
                {
                    return;
                }

                Add(
                    context!.Name,
                    "property",
                    visibility,
                    $"{visibility}{FormatMemberModifiers(node.Modifiers)} " +
                    $"{Normalize(node.Type)} this" +
                    $"{Normalize(node.ParameterList)} {FormatAccessors(node.AccessorList)}");
            }

            public override void VisitConstructorDeclaration(ConstructorDeclarationSyntax node)
            {
                if (!TryGetMemberContext(node.Modifiers, out TypeContext? context, out string visibility))
                {
                    return;
                }

                Add(
                    context!.Name,
                    "constructor",
                    visibility,
                    $"{visibility} ctor{Normalize(node.ParameterList)}");
            }

            public override void VisitMethodDeclaration(MethodDeclarationSyntax node)
            {
                if (!TryGetMemberContext(node.Modifiers, out TypeContext? context, out string visibility))
                {
                    return;
                }

                string genericNames = node.TypeParameterList?.ToString() ?? string.Empty;
                string constraints = string.Concat(
                    node.ConstraintClauses.Select(clause => " " + Normalize(clause)));
                Add(
                    context!.Name,
                    "method",
                    visibility,
                    $"{visibility}{FormatMemberModifiers(node.Modifiers)} " +
                    $"{Normalize(node.ReturnType)} " +
                    $"{node.Identifier.ValueText}{genericNames}" +
                    $"{Normalize(node.ParameterList)}{constraints}");
            }

            public override void VisitOperatorDeclaration(OperatorDeclarationSyntax node)
            {
                if (!TryGetMemberContext(node.Modifiers, out TypeContext? context, out string visibility))
                {
                    return;
                }

                Add(
                    context!.Name,
                    "method",
                    visibility,
                    $"{visibility}{FormatMemberModifiers(node.Modifiers)} " +
                    $"{Normalize(node.ReturnType)} operator " +
                    $"{node.OperatorToken.ValueText}{Normalize(node.ParameterList)}");
            }

            public override void VisitConversionOperatorDeclaration(
                ConversionOperatorDeclarationSyntax node)
            {
                if (!TryGetMemberContext(node.Modifiers, out TypeContext? context, out string visibility))
                {
                    return;
                }

                Add(
                    context!.Name,
                    "method",
                    visibility,
                    $"{visibility}{FormatMemberModifiers(node.Modifiers)} " +
                    $"{node.ImplicitOrExplicitKeyword.ValueText} operator " +
                    $"{Normalize(node.Type)}{Normalize(node.ParameterList)}");
            }

            private void VisitTypeDeclaration(
                TypeDeclarationSyntax node,
                string kind,
                Action visitChildren)
            {
                string visibility = GetTypeVisibility(node.Modifiers);
                bool visible = IsTypeVisible(visibility);
                int arity = node.TypeParameterList?.Parameters.Count ?? 0;
                string typeName = BuildTypeName(node.Identifier.ValueText, arity, node);
                bool isSealed = node.Modifiers.Any(SyntaxKind.SealedKeyword) ||
                    node.Modifiers.Any(SyntaxKind.StaticKeyword) ||
                    kind.Contains("struct", StringComparison.Ordinal);
                _types.Push(new TypeContext(typeName, visible, isSealed, visibility));
                if (visible)
                {
                    string constraints = string.Concat(
                        node.ConstraintClauses.Select(clause => " " + Normalize(clause)));
                    Add(
                        typeName,
                        "type",
                        visibility,
                        $"{visibility}{FormatTypeModifiers(node.Modifiers)} {kind} {typeName}" +
                        $"{FormatBaseList(node.BaseList)}{constraints}");
                }

                visitChildren();
                _types.Pop();
            }

            private bool IsTypeVisible(string visibility)
            {
                if (_types.Count == 0)
                {
                    return visibility == "public";
                }

                TypeContext parent = _types.Peek();
                if (!parent.Visible)
                {
                    return false;
                }

                return visibility == "public" ||
                    visibility == "protected" && !parent.IsSealed;
            }

            private bool TryGetMemberContext(
                SyntaxTokenList modifiers,
                out TypeContext? context,
                out string visibility)
            {
                context = _types.Count == 0 ? null : _types.Peek();
                visibility = GetMemberVisibility(modifiers);
                if (context == null || !context.Visible)
                {
                    return false;
                }

                return visibility == "public" ||
                    visibility == "protected" && !context.IsSealed;
            }

            private string BuildTypeName(
                string name,
                int arity,
                SyntaxNode declaration)
            {
                string ownName = arity == 0 ? name : name + "`" + arity;
                if (_types.Count > 0)
                {
                    return _types.Peek().Name + "+" + ownName;
                }

                List<string> namespaces = declaration.Ancestors()
                    .OfType<BaseNamespaceDeclarationSyntax>()
                    .Reverse()
                    .Select(item => item.Name.ToString())
                    .ToList();
                return namespaces.Count == 0
                    ? ownName
                    : string.Join(".", namespaces) + "." + ownName;
            }

            private void Add(
                string typeName,
                string kind,
                string visibility,
                string signature)
            {
                _entries.Add(
                    new PublicApiInventory.ApiEntry
                    {
                        Assembly = _assembly.Name,
                        OwnerKind = _assembly.Ownership.Kind,
                        PrimaryOwner = _assembly.Ownership.PrimaryOwner,
                        Owners = _assembly.Ownership.Owners,
                        Campaign = _assembly.Ownership.Campaign,
                        Type = typeName,
                        Kind = kind,
                        Visibility = visibility,
                        Signature = signature,
                        SourceMode = "source-fallback",
                        SourcePath = _sourcePath,
                    });
            }

            private static string GetTypeVisibility(SyntaxTokenList modifiers)
            {
                if (modifiers.Any(SyntaxKind.PublicKeyword))
                {
                    return "public";
                }

                if (modifiers.Any(SyntaxKind.ProtectedKeyword) &&
                    !modifiers.Any(SyntaxKind.PrivateKeyword))
                {
                    return "protected";
                }

                return "internal";
            }

            private static string GetMemberVisibility(SyntaxTokenList modifiers)
            {
                return GetTypeVisibility(modifiers);
            }

            private static string FormatFieldModifiers(SyntaxTokenList modifiers)
            {
                List<string> result = new();
                if (modifiers.Any(SyntaxKind.StaticKeyword))
                {
                    result.Add("static");
                }

                if (modifiers.Any(SyntaxKind.ConstKeyword))
                {
                    result.Add("const");
                }
                else if (modifiers.Any(SyntaxKind.ReadOnlyKeyword))
                {
                    result.Add("readonly");
                }

                return result.Count == 0 ? string.Empty : " " + string.Join(" ", result);
            }

            private static string FormatMemberModifiers(SyntaxTokenList modifiers)
            {
                List<string> result = new();
                foreach ((SyntaxKind kind, string text) in new[]
                         {
                             (SyntaxKind.StaticKeyword, "static"),
                             (SyntaxKind.AbstractKeyword, "abstract"),
                             (SyntaxKind.VirtualKeyword, "virtual"),
                             (SyntaxKind.OverrideKeyword, "override"),
                             (SyntaxKind.SealedKeyword, "sealed"),
                         })
                {
                    if (modifiers.Any(kind))
                    {
                        result.Add(text);
                    }
                }

                return result.Count == 0 ? string.Empty : " " + string.Join(" ", result);
            }

            private static string FormatTypeModifiers(SyntaxTokenList modifiers)
            {
                List<string> result = new();
                foreach ((SyntaxKind kind, string text) in new[]
                         {
                             (SyntaxKind.StaticKeyword, "static"),
                             (SyntaxKind.AbstractKeyword, "abstract"),
                             (SyntaxKind.SealedKeyword, "sealed"),
                             (SyntaxKind.ReadOnlyKeyword, "readonly"),
                             (SyntaxKind.RefKeyword, "ref"),
                         })
                {
                    if (modifiers.Any(kind))
                    {
                        result.Add(text);
                    }
                }

                return result.Count == 0 ? string.Empty : " " + string.Join(" ", result);
            }

            private static string FormatBaseList(BaseListSyntax? baseList)
            {
                return baseList == null
                    ? string.Empty
                    : " : " + string.Join(", ", baseList.Types.Select(Normalize));
            }

            private static string FormatAccessors(AccessorListSyntax? accessors)
            {
                if (accessors == null)
                {
                    return "{ get; }";
                }

                return "{ " + string.Join(
                    " ",
                    accessors.Accessors.Select(
                        accessor =>
                        {
                            string visibility = GetMemberVisibility(accessor.Modifiers);
                            string prefix = visibility == "internal" ? string.Empty : visibility + " ";
                            return prefix + accessor.Keyword.ValueText + ";";
                        })) + " }";
            }

            private static string Normalize(SyntaxNode node)
            {
                return node.NormalizeWhitespace().ToFullString();
            }

            private sealed record TypeContext(
                string Name,
                bool Visible,
                bool IsSealed,
                string Visibility);
        }
    }
}
