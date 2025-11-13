using System;
using System.CodeDom.Compiler;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace CrossApi.Sourcegen;

public record TypeInfo
{
    public bool IsStatic { get; }
    
    public TypeKind TypeKind { get; }
    
    public string Name { get; }
    
    public string FullyQualifiedNameWithGlobalPrefix { get; }
    
    public string FullyQualifiedName { get; }
    
    public string Namespace { get; }
    
    public TypeInfo? ContainingType { get; }
    
    public Accessibility Accessibility { get; }
    
    public TypeInfo(INamedTypeSymbol typeSymbol)
    {
        IsStatic = typeSymbol.IsStatic;
        TypeKind = typeSymbol.TypeKind;
        Namespace = Utils.GetFullName(typeSymbol.ContainingNamespace, includeGenerics: true);
        Name = typeSymbol.Name;
        Accessibility = typeSymbol.DeclaredAccessibility;

        FullyQualifiedNameWithGlobalPrefix = typeSymbol.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat); //Utils.GetFullName(typeSymbol, includeGenerics: true);
        FullyQualifiedName = FullyQualifiedNameWithGlobalPrefix.Replace("global::", "");
        
        if (typeSymbol.ContainingType != null)
            ContainingType = new TypeInfo(typeSymbol.ContainingType);
    }

    public void AppendClassDeclaration(IndentedTextWriter writer, out int addedIndents)
    {
        addedIndents = 0;
        writer.WriteLine($"namespace {Namespace};");
        writer.WriteLine();
        AppendClassDeclarationWithoutNamespace(writer, ref addedIndents);
    }

    private void AppendClassDeclarationWithoutNamespace(IndentedTextWriter writer, ref int addedIndents)
    {
        ContainingType?.AppendClassDeclarationWithoutNamespace(writer, ref addedIndents);
        
        writer.WriteLine($"{Accessibility.ToCSharpString()} partial {TypeKind.ToCSharpStringInDeclaration()} {Name}");
        writer.WriteLine("{");
        writer.Indent++;
        addedIndents++;
    }
}

public record PropertyInfo
{
    public string Name { get; }
    
    public bool IsPartialDef { get; }
    
    public TypeInfo PropertyType { get; }
    
    public MethodInfo? GetMethod { get; }
    
    public MethodInfo? SetMethod { get; }

    public PropertyInfo(IPropertySymbol symbol)
    {
        Name = symbol.Name;
        PropertyType = new TypeInfo((INamedTypeSymbol)symbol.Type);

        GetMethod = symbol.GetMethod is { } g ? new MethodInfo(g) : null;
        SetMethod = symbol.SetMethod is { } s ? new MethodInfo(s) : null;
        
        IsPartialDef = GetMethod?.IsPartialDef ?? SetMethod?.IsPartialDef ?? false;
    }
}

public record MethodInfo
{
    public string Name { get; }
    
    public bool IsPartialDef { get; }
    
    public bool IsStatic { get; }
    
    public TypeInfo ReturnType { get; }
    
    public bool ReturnsVoid { get; }
    
    public ImmutableArray<ParamInfo> Parameters { get; }
    
    public Accessibility Accessibility { get; }
    
    public MethodInfo(IMethodSymbol symbol)
    {
        Name = symbol.Name;
        IsPartialDef = symbol.IsPartialDefinition;
        ReturnType = new TypeInfo((INamedTypeSymbol)symbol.ReturnType);
        ReturnsVoid = symbol.ReturnsVoid;
        Parameters = symbol.Parameters.AsEnumerable().Select(x => new ParamInfo(x)).ToImmutableArray();
        Accessibility = symbol.DeclaredAccessibility;
        IsStatic = symbol.IsStatic;
    }

    public bool IsPropGetterOrSetter => Name.StartsWith("get_", StringComparison.Ordinal) ||
                                        Name.StartsWith("set_", StringComparison.Ordinal);

    public string CreateDeclarationStart()
    {
        return $"{Accessibility.ToCSharpString()}{(IsStatic ? " static": "")} partial {ReturnType.FullyQualifiedNameWithGlobalPrefix} {Name}(";
    }
}

public record ParamInfo
{
    public string Name { get; }
    
    public TypeInfo Type { get; }
    
    public ParamInfo(IParameterSymbol symbol)
    {
        Name = symbol.Name;
        Type = new TypeInfo((INamedTypeSymbol)symbol.Type);
    }

    public override string ToString()
    {
        return $"{Type.FullyQualifiedNameWithGlobalPrefix} {Name}";
    }
}