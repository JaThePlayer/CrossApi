namespace CrossApi;

public sealed class ModImportAttribute(string apiName) : Attribute
{
    public string ApiName { get; } = apiName;
}

public sealed class ModImplementationAttribute(string apiName) : Attribute
{
    public string ApiName { get; } = apiName;
}