using System.Diagnostics.CodeAnalysis;

namespace CrossApi;

public interface IFuncBinding
{
    internal object Invoke(Span<object?> args);
    
    public bool IsAvailable { get; }
}

public interface IFuncBinding<out TRet> : IFuncBinding
{
    public TRet Invoke();
}

public interface IFuncBinding<in TArg, out TRet> : IFuncBinding
{
    public TRet Invoke(TArg arg);
}

public interface IFuncBinding<in TArg1, in TArg2, out TRet> : IFuncBinding
{
    public TRet Invoke(TArg1 arg1, TArg2 arg2);
}

public interface IFuncBinding<in TArg1, in TArg2, in TArg3, out TRet> : IFuncBinding
{
    public TRet Invoke(TArg1 arg1, TArg2 arg2, TArg3 arg3);
}

internal class DynamicFuncBinding : IFuncBinding
{
    public required MethodRegistry MethodRegistry { get; set; }

    public required Type TargetType { get; set; }

    public required Type[] ArgTypes { get; set; }
    
    public required string MethodName { get; set; }

    protected bool TryGetMethodData([NotNullWhen(true)] out MethodData? methodData)
    {
        var allMethods = MethodRegistry.GetMethodsByName(MethodName);

        if (allMethods is [var only])
        {
            methodData = only;
            return true;
        }
        
        // TODO: overloads

        methodData = default;
        return false;
    }
    
    protected MethodData GetMethodData()
    {
        if (TryGetMethodData(out var method))
            return method;
        
        // TODO: overloads
        
        throw new MissingApiMethodException(MethodRegistry.TypeApiName, MethodName);
    }

    public object Invoke(Span<object?> args)
    {
        var m = GetMethodData();
        
        return BindingUtils.To(m.Invoke(args), TargetType)!;
    }

    public bool IsAvailable => TryGetMethodData(out _);
}

internal sealed class DynamicFuncBinding<TRet> : DynamicFuncBinding, IFuncBinding<TRet>
{
    public TRet Invoke()
    {
        return (TRet)Invoke([]);
    }
}

internal sealed class DynamicFuncBinding<TArg, TRet> : DynamicFuncBinding, IFuncBinding<TArg, TRet>
{
    public TRet Invoke(TArg arg)
    {
        return (TRet)Invoke([ arg ]);
    }
}

internal sealed class DynamicFuncBinding<TArg1, TArg2, TRet> : DynamicFuncBinding, IFuncBinding<TArg1, TArg2, TRet>
{
    public TRet Invoke(TArg1 arg1, TArg2 arg2)
    {
        return (TRet)Invoke([ arg1, arg2 ]);
    }
}

internal sealed class DynamicFuncBinding<TArg1, TArg2, TArg3, TRet> : DynamicFuncBinding, IFuncBinding<TArg1, TArg2, TArg3, TRet>
{
    public TRet Invoke(TArg1 arg1, TArg2 arg2, TArg3 arg3)
    {
        return (TRet)Invoke([ arg1, arg2, arg3 ]);
    }
}

public sealed class MissingApiMethodException(string typeName, string methodName) : Exception
{
    public override string Message => $"Api Method '{typeName}.{methodName}' is not exported!";
}