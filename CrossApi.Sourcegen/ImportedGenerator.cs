using System.CodeDom.Compiler;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;


namespace CrossApi.Sourcegen;

/// <summary>
/// A sample source generator that creates a custom report based on class properties. The target class should be annotated with the 'Generators.ReportAttribute' attribute.
/// When using the source code as a baseline, an incremental source generator is preferable because it reduces the performance overhead.
/// </summary>
[Generator]
public class ImportedGenerator : IIncrementalGenerator
{
    public sealed record ImportedInfo
    {
        public ImportedInfo(string apiName, TypeInfo declaringType, ImmutableArray<PropertyInfo> properties, ImmutableArray<MethodInfo> methods)
        {
            ApiName = apiName;
            DeclaringType = declaringType;
            Properties = properties;
            Methods = methods;
        }

        public string ApiName { get; }
        
        public TypeInfo DeclaringType { get; }
        
        public ImmutableArray<PropertyInfo> Properties { get; }
        
        public ImmutableArray<MethodInfo> Methods { get; } 
    }
    
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var provider = context.SyntaxProvider.ForAttributeWithMetadataName(SharedInfo.ModImportAttribute, 
            (node, token) => true,
            ((syntaxContext, token) =>
            {
                var name = syntaxContext.Attributes.FirstOrDefault()?.ConstructorArguments.ElementAtOrDefault(0).Value?.ToString();
                if (name is null)
                    return null;

                var semanticModel = syntaxContext.SemanticModel;
                
                if (semanticModel.GetDeclaredSymbol(syntaxContext.TargetNode) is not INamedTypeSymbol classSymbol)
                    return null;

                var typeInfo = new TypeInfo(classSymbol);
                
                var properties = classSymbol.GetMembers()
                    .OfType<IPropertySymbol>()
                    .Select(x => new PropertyInfo(x))
                    .Where(x => x.IsPartialDef)
                    .ToImmutableArray();

                var methods = classSymbol.GetMembers()
                    .OfType<IMethodSymbol>()
                    .Select(x => new MethodInfo(x))
                    .Where(x => x.IsPartialDef && !x.IsPropGetterOrSetter)
                    .ToImmutableArray();
                
                return new ImportedInfo(name, typeInfo, properties, methods);
            }));

        // Generate the source code.
        context.RegisterSourceOutput(context.CompilationProvider.Combine(provider.Where(x=> x != null).Collect()),
            ((ctx, t) => GenerateCode(ctx, t.Left, t.Right!)));
    }
    
    private void GenerateCode(SourceProductionContext context, Compilation compilation,
        ImmutableArray<ImportedInfo> classDeclarations)
    {
        foreach (var info in classDeclarations)
        {
            using var strWriter = new StringWriter();
            using var writer = new IndentedTextWriter(strWriter, "\t");
            
            using var importBindingsStrWriter = new StringWriter();
            using var importBindingsWriter = new IndentedTextWriter(importBindingsStrWriter, "\t");

            info.DeclaringType.AppendClassDeclaration(writer, out var classDeclIndents);
            
            if (info.DeclaringType.IsStatic)
                continue; // TODO
            
            writer.WriteLine("public global::CrossApi.IExported Underlying { get; set; } = null!;");
            writer.WriteLine();

            foreach (var prop in info.Properties)
            {
                var bindingVarName = $"_binding{prop.Name}";
                writer.WriteLine($"private static global::CrossApi.IPropertyBinding<{info.DeclaringType.FullyQualifiedNameWithGlobalPrefix}, {prop.PropertyType.FullyQualifiedNameWithGlobalPrefix}> {bindingVarName};");
                writer.WriteLine();
                
                writer.WriteLine($"public partial {prop.PropertyType.FullyQualifiedNameWithGlobalPrefix} {prop.Name}");
                writer.WriteLine("{");
                writer.Indent++;
                if (prop.GetMethod != null)
                    writer.WriteLine($"get => {bindingVarName}.Get(this);");
                if (prop.SetMethod != null)
                    writer.WriteLine($"set => {bindingVarName}.Set(this, value);");
                writer.Indent--;
                writer.WriteLine("}");
                writer.WriteLine();
                
                importBindingsWriter.WriteLine($"exportData.CreatePropertyBinding(nameof({prop.Name}), out {bindingVarName});");
            }
            
            foreach (var method in info.Methods)
            {
                // private static IFuncBinding<Person, string> _nameLowerBinding = null!;
                var bindingVarName = $"_bindingMethod{method.Name}";
                var argGenerics = string.Join(", ",
                    method.Parameters.AsEnumerable().Select(x => x.Type.FullyQualifiedNameWithGlobalPrefix));
                var argsWithTypes = string.Join(", ",
                    method.Parameters.AsEnumerable().Select(x => x.ToString()));
                var argsWithoutTypes = string.Join(", ",
                    method.Parameters.AsEnumerable().Select(x => x.Name));
                if (argGenerics != "")
                    argGenerics = ", " + argGenerics;
                if (argsWithoutTypes != "")
                    argsWithoutTypes = ", " + argsWithoutTypes;
                if (!method.ReturnsVoid)
                    argGenerics += $", {method.ReturnType.FullyQualifiedNameWithGlobalPrefix}";
                
                writer.WriteLine($"private static global::CrossApi.IFuncBinding<{info.DeclaringType.FullyQualifiedNameWithGlobalPrefix}{argGenerics}> {bindingVarName};");
                writer.WriteLine();
                
                writer.WriteLine($"public partial {method.ReturnType.FullyQualifiedNameWithGlobalPrefix} {method.Name}({argsWithTypes})");
                writer.WriteLine("{");
                writer.Indent++;
                writer.WriteLine($"{(method.ReturnsVoid ? "" : "return ")}{bindingVarName}.Invoke(this{argsWithoutTypes});");
                writer.Indent--;
                writer.WriteLine("}");
                writer.WriteLine();
                
                importBindingsWriter.WriteLine($"exportData.CreateFuncBinding(nameof({method.Name}), out {bindingVarName});");
            }
            
            writer.WriteLine("static void global::CrossApi.IImported.ImportBindings(global::CrossApi.IImportCtx ctx, global::CrossApi.IExportData exportData)");
            writer.WriteLine("{");
            writer.Indent++;
            writer.WriteLine(importBindingsStrWriter.ToString().TrimEnd());
            writer.Indent--;
            writer.WriteLine("}");
            
            Utils.CloseCurlyBrackets(writer, classDeclIndents);
            
            context.AddSource($"{info.ApiName}_{info.DeclaringType.FullyQualifiedName}.g.cs", SourceText.From(strWriter.ToString(), Encoding.UTF8));
        }

    }
}