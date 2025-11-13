namespace CrossApi;

public interface IExportData
{
    public string ApiName { get; }

    public IPropertyBinding<TSrc, TProp> CreatePropertyBinding<TSrc, TProp>(string propName)
        where TSrc : IImported;

    public TBinding CreateFuncBinding<TBinding>(string methodName) where TBinding : IFuncBinding;
    
    public TBinding CreateStaticFuncBinding<TBinding>(string methodName) where TBinding : IFuncBinding;
}

public sealed class ExportData(string apiName, StaticExportData staticExportData) : IExportData
{
    public string ApiName { get; } = apiName;
    public Type? Type { get; set; }
    
    private readonly Dictionary<string, UnknownPropertyBindable> _props = new();
    
    private readonly MethodRegistry _methods = new(apiName);

    private readonly StaticExportData _staticExportData = staticExportData;

    private UnknownPropertyBindable GetProperty(string propName)
    {
        if (!_props.TryGetValue(propName, out var bindable))
        {
            bindable = new UnknownPropertyBindable(ApiName, propName);
            return _props[propName] = bindable;
        }

        return bindable;
    }
    
    public IPropertyBinding<TSrc, TProp> CreatePropertyBinding<TSrc, TProp>(string propName)
        where TSrc : IImported
    {
        return GetProperty(propName).CreateBinding<TSrc, TProp>();
    }
    
    public TBinding CreateFuncBinding<TBinding>(string methodName) where TBinding : IFuncBinding
    {
        return _methods.CreateBinding<TBinding>(methodName);
    }
    
    public TBinding CreateStaticFuncBinding<TBinding>(string methodName) where TBinding : IFuncBinding
    {
        return _staticExportData.Methods.CreateBinding<TBinding>(methodName);
    }

    public void RegisterFrom(Type t)
    {
        Reset();

        foreach (var prop in t.GetProperties())
        {
            var propData = GetProperty(prop.Name);
            propData.SetProperty(prop);
        }

        foreach (var method in t.GetMethods())
        {
            _methods.Register(method.Name, method);
        }
    }

    private void Reset()
    {
        _methods.Clear();
    }
}

public static class ExportDataExt
{
    public static void CreatePropertyBinding<TSrc, TProp>(this IExportData data, string propName,
        out IPropertyBinding<TSrc, TProp> bindable)
        where TSrc : IImported => bindable = data.CreatePropertyBinding<TSrc, TProp>(propName);
    
    public static void CreateFuncBinding<TBinding>(this IExportData data, string methodName, out TBinding binding)
        where TBinding : IFuncBinding => binding = data.CreateFuncBinding<TBinding>(methodName);
    
    public static void CreateStaticFuncBinding<TBinding>(this IExportData data, string methodName, out TBinding binding)
        where TBinding : IFuncBinding => binding = data.CreateStaticFuncBinding<TBinding>(methodName);
}