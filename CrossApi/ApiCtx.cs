using System.Reflection;

namespace CrossApi;

public interface IApiCtx : IExportCtx
{

}

public interface IImportCtx
{
    public ExportData ResolveType(string apiName);
}

public interface IExportCtx : IImportCtx
{
    public void RegisterType(Type type);
}


public sealed class ApiCtx : IApiCtx
{
    private readonly Dictionary<string, ExportData> _types = new();
    
    private readonly Dictionary<string, InterfaceData> _interfaces = new();
    
    private readonly Dictionary<string, StaticExportData> _staticTypes = new();
    
    public ExportData ResolveType(string apiName)
    {
        if (_types.TryGetValue(apiName, out var data))
            return data;

        data = new ExportData(apiName, GetStaticExportData(apiName));
        _types[apiName] = data;
        return data;
    }
    
    public InterfaceData ResolveInterface(string apiName)
    {
        if (_interfaces.TryGetValue(apiName, out var data))
            return data;

        data = new InterfaceData(apiName, GetStaticExportData(apiName));
        _interfaces[apiName] = data;
        return data;
    }
    
    private StaticExportData GetStaticExportData(string apiName)
    {
        if (_staticTypes.TryGetValue(apiName, out var data))
            return data;
        
        return _staticTypes[apiName] = new(apiName);
    }

    private void RegisterExportType(Type type)
    {
        if (type.GetCustomAttribute<ModExportAttribute>() is not {} exportAttribute)
            throw new Exception($"Api Export type '{type.FullName}' is missing the [ModExport] attribute.");

        if (type.IsStatic())
        {
            GetStaticExportData(exportAttribute.ApiName).RegisterFrom(type);
        }
        else if (type.IsInterface)
        {
            ResolveInterface(exportAttribute.ApiName).RegisterExportFrom(type);
        }
        else
        {
            ResolveType(exportAttribute.ApiName).RegisterFrom(type);
        }
    }
    
    private void RegisterImportType(Type type)
    {
        if (type.GetCustomAttribute<ModImportAttribute>() is not {} importAttribute)
            throw new Exception($"Api Import type '{type.FullName}'is missing the [ModImport] attribute.");

        var apiName = importAttribute.ApiName;
        
        if (type.IsStatic())
        {
            GetStaticExportData(apiName).ImportInto(type);
        }
        else if (type.IsAssignableTo(typeof(IImported)))
        {
            GetStaticExportData(apiName).ImportInto(type);
            IExportData d;
            if (Utils.FindInterfaceWithModExportAttribute(type, apiName) is {}
                || Utils.FindInterfaceWithModImplementationAttribute(type, apiName) is {})
            {
                d = ResolveInterface(apiName);
            }
            else
            {
                d = ResolveType(apiName);
            }
                
            (type.GetMethod("global::CrossApi.IImported.ImportBindings", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public) 
             ?? type.GetMethod("CrossApi.IImported.ImportBindings", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)
             ?? type.GetMethod(nameof(IImported.ImportBindings), BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public))!
                .Invoke(null, [this, d ]);
        }
    }

    private void RegisterImplementationType(Type type)
    {
        if (type.GetCustomAttribute<ModImplementationAttribute>() is not {} implementationAttribute)
            throw new Exception($"Api Implementation type '{type.FullName}'is missing the [ModImplementation] attribute.");
        
        if (!type.IsInterface)
            throw new Exception("Api Implementation type must be an interface.");
        
        var data = ResolveInterface(implementationAttribute.ApiName);
        data.RegisterImplementationFrom(type);
    }

    private void AutoImportNestedTypes(Type baseType)
    {
        foreach (var nested in baseType.GetNestedTypes(BindingFlags.Public | BindingFlags.NonPublic))
        {
            RegisterType(nested);
        }
    }

    public void RegisterType(Type type)
    {
        if (type.GetCustomAttribute<ModImportAttribute>() is { })
            RegisterImportType(type);
        if (type.GetCustomAttribute<ModExportAttribute>() is { })
            RegisterExportType(type);
        if (type.GetCustomAttribute<ModImplementationAttribute>() is { })
            RegisterImplementationType(type);

        AutoImportNestedTypes(type);
    }
}
