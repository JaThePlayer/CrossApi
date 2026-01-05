using System.Reflection;

namespace CrossApi;

public class StaticExportData(string apiName)
{
    public string ApiName { get; } = apiName;
    
    public Type? Type { get; private set; }

    private readonly MethodRegistry _methods = new(apiName);
    
    public MethodRegistry Methods => _methods;

    public void RegisterFrom(Type type)
    {
        Type = type;
        
        _methods.Clear();
        _methods.RegisterFrom(type);
    }
}

public sealed class MethodData(MethodInfo methodInfo)
{
    public MethodData(Delegate dele) : this(dele.Method)
    {
        Target = dele.Target;
    }
    
    public object? Target { get; }
    
    public MethodInfo MethodInfo { get; } = methodInfo;
    
    public ParameterInfo[] Parameters { get; } = methodInfo.GetParameters();
    
    public MethodInvoker Invoker { get; } = MethodInvoker.Create(methodInfo);
    
    public object Invoke(Span<object?> args)
    {
        var parameters = Parameters;

        var self = Target;
        if (self is null && !MethodInfo.IsStatic)
        {
            self = BindingUtils.To(args[0], MethodInfo.DeclaringType!);
            args = args[1..];
        }

        for (int i = 0; i < args.Length; i++)
        {
            args[i] = BindingUtils.To(args[i], parameters[i].ParameterType);
        }
        
        return Invoker.Invoke(self, args)!;
    }
}