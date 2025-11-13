using System.Diagnostics.CodeAnalysis;
using System.Reflection;

namespace CrossApi;

public class InterfaceData(string apiName, StaticExportData staticExportData) : IExportData
{
    public string ApiName { get; } = apiName;

    public Type? ExportType { get; private set; }
    
    public Dictionary<Type, MethodRegistry> Methods { get; } = new();
    
    private readonly Dictionary<string, InterfacePropertyBindable> _props = new();
    
    private readonly StaticExportData _staticExportData = staticExportData;
    
    private InterfacePropertyBindable GetProperty(string propName)
    {
        if (_props.TryGetValue(propName, out var prop))
            return prop;
        
        prop = new InterfacePropertyBindable
        {
            InterfaceData = this,
        };
        _props[propName] = prop;

        return prop;
    }
    
    
    public void RegisterExportFrom(Type type)
    {
        ExportType = type;
        RegisterImplementationFrom(type);
    }

    public void RegisterImplementationFrom(Type type)
    {
        var reg = new MethodRegistry(ApiName);
        Methods[type] = reg;
        
        reg.RegisterFrom(type);
        
        foreach (var prop in type.GetProperties())
        {
            var propData = GetProperty(prop.Name);
            propData.SetProperty(type, prop);
        }
    }
    
    public IPropertyBinding<TSrc, TProp> CreatePropertyBinding<TSrc, TProp>(string propName) where TSrc : IImported
    {
        var prop = GetProperty(propName);

        return prop.CreateBinding<TSrc, TProp>();
    }

    public TBinding CreateFuncBinding<TBinding>(string methodName) where TBinding : IFuncBinding
    {
        return (TBinding)CreateBinding(methodName, typeof(TBinding));
    }
    
    public TBinding CreateStaticFuncBinding<TBinding>(string methodName) where TBinding : IFuncBinding
    {
        return _staticExportData.Methods.CreateBinding<TBinding>(methodName);
    }
    
    private IFuncBinding CreateBinding(string methodName, Type t)
    {
        if (!t.IsInterface)
            throw new ArgumentException($"Type {t.FullName} is not an interface");
        
        var genArgs = t.GenericTypeArguments;
        var baseType = genArgs.Length switch
        {
            1 => typeof(InterfaceDynamicFuncBinding<>),
            2 => typeof(InterfaceDynamicFuncBinding<,>),
            3 => typeof(InterfaceDynamicFuncBinding<,,>),
            4 => typeof(InterfaceDynamicFuncBinding<,,,>),
            _ => throw new ArgumentException($"Type '{t.FullName}' is not supported.")
        };
        var type = baseType.MakeGenericType(genArgs);
        var binding = (InterfaceDynamicFuncBinding)Activator.CreateInstance(type)!;
        binding.InterfaceData = this;
        binding.MethodName = methodName;
        binding.ArgTypes = genArgs[..^1];
        binding.TargetType = genArgs[^1];
        
        return binding;
    }

    internal Type GetInterfaceTypeFrom(IImported obj)
    {
        var underlying = obj.Underlying;
        var interfaceType = 
            Utils.FindInterfaceWithModImplementationAttribute(underlying.GetType(), ApiName)
            ?? Utils.FindInterfaceWithModExportAttribute(underlying.GetType(), ApiName);
        
        return interfaceType ?? throw new Exception($"Could not find interface from '{underlying}'");
    }
}

internal class InterfacePropertyBindable : IPropertyBindable
{
    public required InterfaceData InterfaceData { get; set; }
    
    public Dictionary<Type, UnknownPropertyBindable> Bindables { get; } = new();
    
    public IPropertyBinding<TSrc, TProp> CreateBinding<TSrc, TProp>() where TSrc : IImported
    {
        return new InterfacePropertyBinding<TSrc, TProp>(this);
    }

    public void SetProperty(Type type, PropertyInfo prop)
    {
        if (!Bindables.TryGetValue(type, out var bindable))
            Bindables.Add(type, bindable = new(InterfaceData.ApiName, prop.Name));

        bindable.SetProperty(prop);
    }
    
    class InterfacePropertyBinding<TSrc, TProp>(InterfacePropertyBindable interfaceBindable) : IPropertyBinding<TSrc, TProp>
        where TSrc : IImported
    {
        public bool IsAvailable => false;// bindable._declaringType is not null;
        public bool HasGetter => false;//  bindable._getter is not null;
        public bool HasSetter => false;// bindable._setter is not null;

        private UnknownPropertyBindable GetBindable(IImported obj)
        {
            var interfaceType = interfaceBindable.InterfaceData.GetInterfaceTypeFrom(obj);

            return interfaceBindable.Bindables[interfaceType];
        }
        
        public TProp Get(TSrc obj)
        {
            var bindable = GetBindable(obj);
            
            if (bindable.DeclaringType is null)
                throw new PropertyNotExportedException(bindable.TypeApiName, bindable.PropertyName);
            if (bindable.Getter is null)
                throw new PropertyGetterNotExportedException(bindable.TypeApiName, bindable.PropertyName);

            return BindingUtils.To<TProp>(bindable.Getter(obj));
        }

        public void Set(TSrc obj, TProp value)
        {
            var bindable = GetBindable(obj);
            
            if (bindable.DeclaringType is null || bindable.PropertyType is null)
                throw new PropertyNotExportedException(bindable.TypeApiName, bindable.PropertyName);
            if (bindable.Setter is null)
                throw new PropertySetterNotExportedException(bindable.TypeApiName, bindable.PropertyName);
            
            bindable.Setter.Invoke(BindingUtils.To(obj, bindable.DeclaringType), BindingUtils.To(value, bindable.PropertyType));
        }
    }
}

internal class InterfaceDynamicFuncBinding : IFuncBinding
{
    public required InterfaceData InterfaceData { get; set; }

    public required Type TargetType { get; set; }

    public required Type[] ArgTypes { get; set; }
    
    public required string MethodName { get; set; }

    protected bool TryGetMethodData(IImported self, [NotNullWhen(true)] out MethodData? methodData)
    {
        var interfaceType = InterfaceData.GetInterfaceTypeFrom(self);
        var allMethods = InterfaceData.Methods[interfaceType].GetMethodsByName(MethodName);

        if (allMethods is [var only])
        {
            methodData = only;
            return true;
        }
        
        // TODO: overloads

        methodData = default;
        return false;
    }
    
    protected MethodData GetMethodData(IImported self)
    {
        if (TryGetMethodData(self, out var method))
            return method;
        
        // TODO: overloads
        
        throw new MissingApiMethodException(InterfaceData.ApiName, MethodName);
    }

    public object Invoke(Span<object?> args)
    {
        var self = args[0] as IImported;
        var m = GetMethodData(self);
        
        return BindingUtils.To(m.Invoke(args), TargetType)!;
    }

    public bool IsAvailable => false;//TryGetMethodData(out _);
}

internal sealed class InterfaceDynamicFuncBinding<TRet> : InterfaceDynamicFuncBinding, IFuncBinding<TRet>
{
    public TRet Invoke()
    {
        return (TRet)Invoke([]);
    }
}

internal sealed class InterfaceDynamicFuncBinding<TArg, TRet> : InterfaceDynamicFuncBinding, IFuncBinding<TArg, TRet>
{
    public TRet Invoke(TArg arg)
    {
        return (TRet)Invoke([ arg ]);
    }
}


internal sealed class InterfaceDynamicFuncBinding<TArg1, TArg2, TRet> : InterfaceDynamicFuncBinding, IFuncBinding<TArg1, TArg2, TRet>
{
    public TRet Invoke(TArg1 arg1, TArg2 arg2)
    {
        return (TRet)Invoke([ arg1, arg2 ]);
    }
}

internal sealed class InterfaceDynamicFuncBinding<TArg1, TArg2, TArg3, TRet> : InterfaceDynamicFuncBinding, IFuncBinding<TArg1, TArg2, TArg3, TRet>
{
    public TRet Invoke(TArg1 arg1, TArg2 arg2, TArg3 arg3)
    {
        return (TRet)Invoke([ arg1, arg2, arg3 ]);
    }
}