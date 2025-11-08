namespace CrossApi;

public sealed class ModExportAttribute(string apiName) : Attribute
{
    public string ApiName { get; } = apiName;
}