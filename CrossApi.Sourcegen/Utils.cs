using System;
using System.CodeDom.Compiler;
using Microsoft.CodeAnalysis;

namespace CrossApi.Sourcegen;

public static class Utils
{
    public static string GetFullName(ISymbol symbol, bool includeGenerics)
    {
        var name = symbol.Name;
        INamespaceSymbol? ns = symbol.ContainingNamespace;
        while (ns is { Name: not "" and not "<global namespace>" })
        {
            name = $"{ns.Name}.{name}";
            ns = ns.ContainingNamespace;
        }

        if (includeGenerics && symbol is INamedTypeSymbol { IsGenericType: true } namedTypeSymbol)
        {
            name += "<";
            foreach (var param in namedTypeSymbol.TypeArguments)
            {
                name += GetFullName(param, includeGenerics: true);
            }
            name += ">";
        }

        return name;
    }

    public static void CloseCurlyBrackets(IndentedTextWriter writer, int n)
    {
        while (n > 0)
        {
            writer.Indent--;
            writer.WriteLine("}");
            n--;
        }
    }

    public static string ToCSharpString(this Accessibility accessibility) => accessibility switch
    {
        Accessibility.NotApplicable => "",
        Accessibility.Private => "private",
        Accessibility.ProtectedAndInternal => "protected internal", // todo: really?
        Accessibility.Protected => "protected",
        Accessibility.Internal => "internal",
        Accessibility.ProtectedOrInternal => "protected internal", // todo: really?
        Accessibility.Public => "public",
        _ => throw new ArgumentOutOfRangeException(nameof(accessibility), accessibility, null)
    };

    public static string ToCSharpStringInDeclaration(this TypeKind kind) => kind switch
    {
        TypeKind.Class => "class",
        TypeKind.Delegate => "delegate",
        TypeKind.Enum => "enum",
        TypeKind.Interface => "interface",
        TypeKind.Struct => "struct",
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null)
    };
}