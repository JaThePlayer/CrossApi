using System.Reflection;

namespace CrossApi;

internal static class Utils
{
    /// <summary>
    /// Determines if this property is marked as init-only.
    /// </summary>
    /// <param name="property">The property.</param>
    /// <returns>True if the property is init-only, false otherwise.</returns>
    /// <remarks>https://alistairevans.co.uk/2020/11/01/detecting-init-only-properties-with-reflection-in-c-9/</remarks>
    public static bool IsInitOnly(this PropertyInfo property)
    {
        if (!property.CanWrite || property.SetMethod is null)
        {
            return false;
        }
 
        // Get the modifiers applied to the return parameter.
        var setMethodReturnParameterModifiers = property.SetMethod.ReturnParameter.GetRequiredCustomModifiers();
 
        // Init-only properties are marked with the IsExternalInit type.
        return setMethodReturnParameterModifiers.Contains(typeof(System.Runtime.CompilerServices.IsExternalInit));
    }

    public static string GetApiNameFromImportedType(this Type type)
    {
        if (type.GetCustomAttribute<ModImportAttribute>() is not {} importAttribute)
            throw new Exception($"Api Import type '{type.FullName}'is missing the [ModImport] attribute.");
        
        return importAttribute.ApiName;
    }
    
    public static string GetApiNameFromExportedType(this Type type)
    {
        if (type.GetCustomAttribute<ModExportAttribute>() is not {} exportAttribute)
            throw new Exception($"Api Export type '{type.FullName}' is missing the [ModExport] attribute.");
        
        return exportAttribute.ApiName;
    }
    
    public static string GetApiNameFromInterfaceImportWrapperType(this Type type)
    {
        if (type.GetCustomAttribute<ModImportAttribute>() is not {} exportAttribute)
            throw new Exception($"Api InterfaceImportWrapper type '{type.FullName}'is missing the [ModImport] attribute.");
        
        return exportAttribute.ApiName;
    }
    
    public static bool IsStatic(this Type type) => type is { IsAbstract: true, IsSealed: true };
    
    
    public static Type? FindInterfaceWithModExportAttribute(Type inType, string apiName)
    {
        foreach (var interfaceType in inType.GetInterfaces())
        {
            if (interfaceType.GetCustomAttribute<ModExportAttribute>() is {} attr && attr.ApiName == apiName)
                return interfaceType;
        }

        return null;
    }
    
    public static Type? FindInterfaceWithModImportAttribute(Type inType, string apiName)
    {
        foreach (var interfaceType in inType.GetInterfaces())
        {
            if (interfaceType.GetCustomAttribute<ModImportAttribute>() is {} attr && attr.ApiName == apiName)
                return interfaceType;
        }

        return null;
    }
    
    public static Type? FindInterfaceWithModImplementationAttribute(Type inType, string apiName)
    {
        foreach (var interfaceType in inType.GetInterfaces())
        {
            if (interfaceType.GetCustomAttribute<ModImplementationAttribute>() is {} attr && attr.ApiName == apiName)
                return interfaceType;
        }

        return null;
    }
    
    public static BindingFlags StaticBindingFlags => BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
}