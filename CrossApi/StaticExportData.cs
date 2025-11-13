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
    
    public void ImportInto(Type type)
    {
        foreach (var field in type.GetFields(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic))
        {
            var fieldType = field.FieldType;
            if (fieldType.IsAssignableTo(typeof(IFuncBinding)))
            {
                var bind = _methods.CreateBinding(field.Name, fieldType);
                field.SetValue(null, bind);
            }
        }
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