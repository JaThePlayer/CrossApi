namespace CrossApi;

public interface IExportData
{
    public string ApiName { get; }

    public IPropertyBinding<TSrc, TProp> CreatePropertyBinding<TSrc, TProp>(string propName)
        where TSrc : IImported;

    public TBinding CreateFuncBinding<TBinding>(string methodName) where TBinding : IFuncBinding;

    public void CreateFuncBinding<TBinding>(string methodName, ref TBinding binding) where TBinding : IFuncBinding;
}

public sealed class ExportData(string apiName) : IExportData
{
    public string ApiName { get; } = apiName;
    public Type? Type { get; set; }
    
    private readonly Dictionary<string, UnknownPropertyBindable> _props = new();
    
    private readonly MethodRegistry _methods = new(apiName);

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
    
    public void CreateFuncBinding<TBinding>(string methodName, ref TBinding binding) where TBinding : IFuncBinding
    {
        binding = _methods.CreateBinding<TBinding>(methodName);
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