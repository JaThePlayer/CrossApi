using System.Reflection;

namespace CrossApi;

public sealed class MethodRegistry(string typeApiName)
{
    public string TypeApiName { get; } = typeApiName;

    private readonly Dictionary<string, List<MethodData>> _methods = new();
    
    public IReadOnlyList<MethodData> GetMethodsByName(string name)
    {
        return _methods.TryGetValue(name, out var list) ? list : [];
    }

    public void Clear()
    {
        _methods.Clear();
    }

    public void RegisterFrom(Type type)
    {
        foreach (var methodInfo in type.GetMethods())
        {
            Register(methodInfo.Name, methodInfo);
        }
    }

    public void Register(string apiName, MethodInfo methodInfo)
    {
        _methods.TryAdd(apiName, []);
        _methods[apiName].Add(new MethodData(methodInfo));
    }
    
    public void Register(string apiName, Delegate dele)
    {
        _methods.TryAdd(apiName, []);
        _methods[apiName].Add(new MethodData(dele));
    }
    
    public T CreateBinding<T>(string methodName) where T : IFuncBinding
    {
        return (T)CreateBinding(methodName, typeof(T));
    }
    
    public IFuncBinding CreateBinding(string methodName, Type t)
    {
        if (!t.IsInterface)
            throw new ArgumentException($"Type {t.FullName} is not an interface");
        
        var genArgs = t.GenericTypeArguments;
        var baseType = genArgs.Length switch
        {
            1 => typeof(DynamicFuncBinding<>),
            2 => typeof(DynamicFuncBinding<,>),
            3 => typeof(DynamicFuncBinding<,,>),
            4 => typeof(DynamicFuncBinding<,,,>),
            _ => throw new ArgumentException($"Type '{t.FullName}' is not supported.")
        };
        var type = baseType.MakeGenericType(genArgs);
        var binding = (DynamicFuncBinding)Activator.CreateInstance(type)!;
        binding.MethodRegistry = this;
        binding.MethodName = methodName;
        binding.ArgTypes = genArgs[..^1];
        binding.TargetType = genArgs[^1];
        
        return binding;
    }
}